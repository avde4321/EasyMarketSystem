using System.Data;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TestDeIa.Application.Common;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Domain.Modules.Inventario;
using TestDeIa.Domain.Modules.Saas.Enums;
using TestDeIa.Infrastructure.Adapters.Out.Saas;
using TestDeIa.Infrastructure.Adapters.Out.Facturacion;
using TestDeIa.Infrastructure.Adapters.Out.Inventario;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Infrastructure.Options;

namespace TestDeIa.Tests.Saas;

public sealed class SqlQuotaFactAttribute : FactAttribute
{
    public SqlQuotaFactAttribute()
    {
        var connectionString = Environment.GetEnvironmentVariable("EASYMARKET_TEST_SQL");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Skip = "Configurar EASYMARKET_TEST_SQL con una base de pruebas aislada y migrada.";
            return;
        }

        try
        {
            var databaseName = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString).InitialCatalog;
            var isTestDatabase = new[] { "test", "qa", "integration" }
                .Any(marker => databaseName.Contains(marker, StringComparison.OrdinalIgnoreCase));
            if (!isTestDatabase)
            {
                Skip = "EASYMARKET_TEST_SQL debe apuntar a una base aislada cuyo nombre incluya Test, QA o Integration.";
            }
        }
        catch (ArgumentException)
        {
            Skip = "EASYMARKET_TEST_SQL no contiene una cadena SQL Server válida.";
        }
    }
}

[Collection("SaasSql")]
public sealed class SaasQuotaSqlConcurrencyTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper output;

    public SaasQuotaSqlConcurrencyTests(Xunit.Abstractions.ITestOutputHelper output) => this.output = output;

    [SqlQuotaFact]
    public async Task TwentyParallelTerminalsCannotReserveMoreThanOneRemainingSlot()
    {
        await using var fixture = await Fixture.CreateAsync();
        var timings = new System.Collections.Concurrent.ConcurrentBag<(double TransactionOpenMs, double ReservationMs)>();
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            await using var db = fixture.Open();
            var transactionOpen = Stopwatch.StartNew();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            transactionOpen.Stop();
            var reservation = Stopwatch.StartNew();
            try
            {
                await new SaaSQuotaValidationService(db).ReservarCupoFacturaAsync(fixture.Company, Guid.NewGuid());
                reservation.Stop();
                await tx.CommitAsync(); return true;
            }
            catch (SaaSQuotaExceededException) { reservation.Stop(); await tx.RollbackAsync(); return false; }
            finally { timings.Add((transactionOpen.Elapsed.TotalMilliseconds, reservation.Elapsed.TotalMilliseconds)); }
        }));
        Assert.Equal(1, results.Count(x => x));
        await using var verify = fixture.Open();
        Assert.Equal(1, await verify.SaasFacturaCupos.CountAsync(x => x.EmpresaId == fixture.Company && x.Estado == "RESERVADO"));
        Assert.Equal(0, await verify.SaasSuscripciones.Where(x => x.EmpresaId == fixture.Company).Select(x => x.FacturasEmitidasMesActual).SingleAsync());
        output.WriteLine($"Cuota concurrente: terminales=20; esperaTransaccionPromedioMs={timings.Average(item => item.TransactionOpenMs):F2}; reservaPromedioMs={timings.Average(item => item.ReservationMs):F2}; reservaMaximaMs={timings.Max(item => item.ReservationMs):F2}; cuposReservados={results.Count(success => success)}.");
    }

    [SqlQuotaFact]
    public async Task TwelveConcurrentAuthorizationCallbacksCountInvoiceOnlyOnce()
    {
        await using var fixture = await Fixture.CreateAsync();
        var invoice = Guid.NewGuid();
        await using (var db = fixture.Open())
        {
            var warehouse = new BodegaEntity { Id = Guid.NewGuid(), EmpresaId = fixture.Company, Codigo = "999", Nombre = "Prueba cuotas" };
            db.Bodegas.Add(warehouse);
            db.Facturas.Add(new FacturaEntity { Id = invoice, EmpresaId = fixture.Company, BodegaId = warehouse.Id,
                Establecimiento = "999", PuntoEmision = "999", Secuencial = 1, AmbienteSri = "1", Estado = FacturaEstado.NO_FIRMADO,
                InventarioAplicado = true, ClaveAcceso = new string('1', 49), FechaEmision = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            await using var db = fixture.Open();
            var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = fixture.Company, UserId = Guid.NewGuid() };
            var repository = new EfFacturacionRepository(db, tenant, null!, new SaaSQuotaValidationService(db), Options.Create(new SriSoftwareProviderOptions { Ruc = "0991111111001" }));
            await repository.MarkFacturaAsAuthorizedAsync(invoice, new string('1', 49), "TEST-AUTORIZACION", "<firmado/>", "Prueba interna de cuota, sin envio SRI", DateTimeOffset.UtcNow);
        }));
        await using var verify = fixture.Open();
        Assert.Equal(1, await verify.SaasFacturaCupos.CountAsync(x => x.EmpresaId == fixture.Company && x.Estado == "CONFIRMADO"));
        Assert.Equal(1, await verify.SaasSuscripciones.Where(x => x.EmpresaId == fixture.Company).Select(x => x.FacturasEmitidasMesActual).SingleAsync());
        Assert.Equal(1, await verify.FacturaSriEventos.CountAsync(x => x.FacturaId == invoice));
    }

    [SqlQuotaFact]
    public async Task ParallelPosSequenceReservationsAreUniqueAndTransactionWaitIsMeasured()
    {
        await using var fixture = await Fixture.CreateAsync();
        var transactionWaits = new System.Collections.Concurrent.ConcurrentBag<double>();
        var allocationDurations = new System.Collections.Concurrent.ConcurrentBag<double>();
        const int emissions = 12;

        var sequences = await Task.WhenAll(Enumerable.Range(0, emissions).Select(async _ =>
        {
            await using var db = fixture.Open();
            var txWait = Stopwatch.StartNew();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            txWait.Stop();
            var allocation = Stopwatch.StartNew();
            var next = await SriNumeracionAllocator.ReserveAsync(db, fixture.Company, "1", "01", "001", "001", CancellationToken.None);
            allocation.Stop();
            await transaction.CommitAsync();
            transactionWaits.Add(txWait.Elapsed.TotalMilliseconds);
            allocationDurations.Add(allocation.Elapsed.TotalMilliseconds);
            return next;
        }));

        Assert.Equal(Enumerable.Range(1, emissions).Select(value => (long)value), sequences.Order());
        await using var verify = fixture.Open();
        var counters = verify.FacturaSecuenciales.Where(row => row.EmpresaId == fixture.Company && row.AmbienteSri == "1" && row.CodigoDocumento == "01");
        var counter = Assert.Single(await counters.ToArrayAsync());
        Assert.Equal(emissions, counter.UltimoSecuencial);
        output.WriteLine($"POS secuenciales: operaciones={emissions}; esperaTransaccionPromedioMs={transactionWaits.Average():F2}; reservaPromedioMs={allocationDurations.Average():F2}; reservaMaximaMs={allocationDurations.Max():F2}; secuencialesUnicos={sequences.Distinct().Count()}.");
    }

    [SqlQuotaFact]
    public async Task ConcurrentInventoryReceiptsPreserveStockAndKardexLedger()
    {
        await using var fixture = await Fixture.CreateAsync();
        var warehouseId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        await using (var setup = fixture.Open())
        {
            setup.Bodegas.Add(new BodegaEntity { Id = warehouseId, EmpresaId = fixture.Company, Codigo = "INV", Nombre = "Bodega concurrencia", IsActive = true, CreatedAt = DateTimeOffset.UtcNow });
            setup.Productos.Add(new ProductoEntity
            {
                Id = productId, EmpresaId = fixture.Company, Codigo = "CONC-INV", Nombre = "Producto concurrencia", UnidadMedida = "Unidad",
                NaturalezaItem = "Mercaderia", CodigoIva = "IVA_0", ControlaStock = true, IsActive = true, CreatedAt = DateTimeOffset.UtcNow
            });
            setup.ProductosBodega.Add(new ProductoBodegaEntity
            {
                ProductoId = productId, BodegaId = warehouseId, EmpresaId = fixture.Company, StockActual = 0, StockMinimo = 0, StockMaximo = 1000, EsActivo = true
            });
            await setup.SaveChangesAsync();
        }

        const int receipts = 10;
        var allOperations = Stopwatch.StartNew();
        await Task.WhenAll(Enumerable.Range(0, receipts).Select(async index =>
        {
            await using var db = fixture.Open();
            var tenant = new TenantContextAccessor { EmpresaId = fixture.Company, UserId = Guid.NewGuid() };
            var repository = new EfInventarioRepository(db, tenant, NullLogger<EfInventarioRepository>.Instance);
            await repository.RegistrarCompraAsync(productId, warehouseId, 1m, 2m, $"CONC-{index}", CancellationToken.None);
        }));
        allOperations.Stop();

        await using var verify = fixture.Open();
        Assert.Equal(receipts, await verify.ProductosBodega.Where(row => row.EmpresaId == fixture.Company && row.ProductoId == productId && row.BodegaId == warehouseId).Select(row => row.StockActual).SingleAsync());
        Assert.Equal(receipts, await verify.KardexMovimientos.CountAsync(row => row.EmpresaId == fixture.Company && row.ProductoId == productId && row.BodegaId == warehouseId));
        Assert.Equal(receipts, await verify.KardexMovimientos.Where(row => row.EmpresaId == fixture.Company && row.ProductoId == productId && row.BodegaId == warehouseId).SumAsync(row => row.CantidadEntrada));
        output.WriteLine($"Kardex concurrencia: ingresos={receipts}; stockFinal={receipts}; movimientos={receipts}; duracionTotalMs={allOperations.Elapsed.TotalMilliseconds:F2}.");
    }

    [SqlQuotaFact]
    public async Task FailedInvoiceTransactionRollsBackItsReservation()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using (var db = fixture.Open())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await new SaaSQuotaValidationService(db).ReservarCupoFacturaAsync(fixture.Company, Guid.NewGuid());
            await tx.RollbackAsync();
        }
        await using var verify = fixture.Open();
        Assert.Empty(await verify.SaasFacturaCupos.Where(x => x.EmpresaId == fixture.Company).ToArrayAsync());
        await using var next = await verify.Database.BeginTransactionAsync();
        await new SaaSQuotaValidationService(verify).ReservarCupoFacturaAsync(fixture.Company, Guid.NewGuid());
        await next.RollbackAsync();
    }

    internal sealed class Fixture : IAsyncDisposable
    {
        public Guid Company { get; } = Guid.NewGuid();
        private readonly int planId = Random.Shared.Next(1000000, int.MaxValue);
        public int PlanId => planId;
        public TestDeIaDbContext Open() => new(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseSqlServer(Environment.GetEnvironmentVariable("EASYMARKET_TEST_SQL")!).Options,
            new TenantContextAccessor { IsSystemContext = true, EmpresaId = Company, UserId = Guid.NewGuid() });

        public static async Task<Fixture> CreateAsync(int userLimit = 0, int pointLimit = 0)
        {
            var fixture = new Fixture();
            await using var db = fixture.Open();
            await using var tx = await db.Database.BeginTransactionAsync();
            db.EmpresasEmisoras.Add(new EmpresaEmisoraEntity { Id = fixture.Company, Ruc = Random.Shared.NextInt64(1000000000000, 9999999999999).ToString(), RazonSocial = "TEST-CUOTAS-" + fixture.Company.ToString("N"), CreatedAt = DateTimeOffset.UtcNow });
            db.SaasPlanes.Add(new SaasPlanEntity { Id = fixture.planId, Nombre = "TEST-CUOTAS-" + fixture.Company.ToString("N"), LimiteFacturasMensuales = 1, LimiteUsuarios = userLimit, LimiteSucursales = pointLimit, PermiteModuloSRI = true, EsActivo = true });
            await db.SaveChangesAsync();
            db.SaasSuscripciones.Add(new SaasSuscripcionEntity { Id = Guid.NewGuid(), EmpresaId = fixture.Company, SaasPlanId = fixture.planId,
                FechaInicio = DateTime.UtcNow.AddDays(-1), FechaVencimiento = DateTime.UtcNow.AddDays(1), EstadoSuscripcion = EstadoSuscripcionSaas.Activa });
            await db.SaveChangesAsync(); await tx.CommitAsync();
            return fixture;
        }
        public async ValueTask DisposeAsync()
        {
            for (var attempt = 0; ; attempt++)
            {
                try { await CleanupAsync(); return; }
                catch (Exception ex) when (attempt < 2 && ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
                { await Task.Delay(100); }
            }
        }
        private async Task CleanupAsync()
        {
            // Solo elimina los datos generados para el Guid exclusivo de esta prueba.
            await using var db = Open();
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.SaasFacturaCupos.Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.FacturaSecuenciales.Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.SaasPagoRegistros.IgnoreQueryFilters().Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            var ids = db.Facturas.Where(x => x.EmpresaId == Company).Select(x => x.Id);
            await db.FacturaSriEventos.Where(x => ids.Contains(x.FacturaId)).ExecuteDeleteAsync();
            await db.Facturas.Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.EmpresaPuntosEmision.IgnoreQueryFilters().Where(x => x.EmpresaEmisoraId == Company).ExecuteDeleteAsync();
            await db.SecurityAuditLogs.Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.SecurityUserEmpresas.IgnoreQueryFilters().Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            var users = await db.SecurityUsers.IgnoreQueryFilters().Where(x => x.EmpresaId == Company).Select(x => x.Id).ToArrayAsync();
            await db.SecurityUserRoles.IgnoreQueryFilters().Where(x => users.Contains(x.UserId)).ExecuteDeleteAsync();
            await db.SecurityUsers.IgnoreQueryFilters().Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.Personas.IgnoreQueryFilters().Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.KardexMovimientos.Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.ProductosBodega.Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.Productos.Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.Bodegas.Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.SaasSuscripciones.Where(x => x.EmpresaId == Company).ExecuteDeleteAsync();
            await db.EmpresasEmisoras.IgnoreQueryFilters().Where(x => x.Id == Company).ExecuteDeleteAsync();
            await db.SaasPlanes.Where(x => x.Id == planId).ExecuteDeleteAsync();
            await tx.CommitAsync();
        }
    }
}
