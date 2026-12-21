using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TestDeIa.Infrastructure.Adapters.Out.OfflinePos;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Requests.OfflinePos;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Application.Modules.Facturacion.Ports.In;
using TestDeIa.Shared.Requests.Facturacion;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Facturacion;

namespace TestDeIa.Tests.OfflinePos;

public sealed class OfflineSyncIdempotencyTests
{
    [Fact]
    public async Task DescuentoSuperiorAlSubtotalNoEmite()
    {
        var empresa = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = empresa };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var emitter = new RecordingFacturacionUseCase();
        var service = new OfflineSyncService(db, emitter, tenant, NullLogger<OfflineSyncService>.Instance);
        var sale = BuildSale(empresa, Guid.NewGuid());
        sale.Items.Single().Descuento = 11m;
        var result = await service.SincronizarVentasOfflineAsync([sale]);
        Assert.False(Assert.Single(result.Resultados).Succeeded);
        Assert.Null(emitter.LastRequest);
    }

    [Theory]
    [InlineData(10, 100, "PendienteAjuste")]
    [InlineData(12, 1, "PendienteAjuste")]
    public async Task RecuperacionNoEmiteSiCambioPrecioOStock(decimal precio, decimal cantidad, string estado)
    {
        var empresa = Guid.NewGuid(); var bodega = Guid.NewGuid(); var producto = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = empresa, IsSystemContext = true };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        db.Productos.Add(new ProductoEntity { Id = producto, EmpresaId = empresa, Codigo = "P", Nombre = "Producto", PrecioVenta = 10, PorcentajeIva = 15, ControlaStock = true, IsActive = true });
        db.ProductosBodega.Add(new ProductoBodegaEntity { EmpresaId = empresa, ProductoId = producto, BodegaId = bodega, StockActual = 5, RowVersion = [1] });
        db.EmpresaPuntosEmision.Add(new EmpresaPuntoEmisionEntity { Id = Guid.NewGuid(), EmpresaEmisoraId = empresa, BodegaId = bodega, Establecimiento = "001", PuntoEmision = "001" });
        await db.SaveChangesAsync(); tenant.IsSystemContext = false;
        var emitter = new RecordingFacturacionUseCase();
        var service = new OfflineSyncService(db, emitter, tenant, NullLogger<OfflineSyncService>.Instance);
        var result = await service.SincronizarVentasOfflineAsync([new VentaOfflineQueueDto { LocalQueueId = Guid.NewGuid(), EmpresaId = empresa,
            ClienteId = Guid.NewGuid(), BodegaId = bodega, Establecimiento = "001", PuntoEmision = "001", FormaPago = "01",
            Items = [new VentaOfflineDetalleDto { ProductoId = producto, Cantidad = cantidad, PrecioUnitario = precio }] }]);
        Assert.Equal(estado, Assert.Single(result.Resultados).Estado);
        Assert.Null(emitter.LastRequest);
    }

    [Fact]
    public async Task LoteGrandeDeVentasDeOtraEmpresaNoEmite()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.NewGuid() };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var emitter = new RecordingFacturacionUseCase();
        var service = new OfflineSyncService(db, emitter, tenant, NullLogger<OfflineSyncService>.Instance);
        var sales = Enumerable.Range(0, 1000).Select(_ => new VentaOfflineQueueDto { LocalQueueId = Guid.NewGuid(), EmpresaId = Guid.NewGuid() }).ToArray();
        var result = await service.SincronizarVentasOfflineAsync(sales);
        Assert.Equal(1000, result.ErroresValidacion);
        Assert.Null(emitter.LastRequest);
    }
    [Fact]
    public async Task ReintentoDeLaMismaOperacionDevuelveFacturaExistenteSinEmitirOtra()
    {
        var tenantId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        await using var fixture = await CreateFixtureAsync(tenantId, operationId);
        var service = new OfflineSyncService(fixture.Db, null!, fixture.Tenant, NullLogger<OfflineSyncService>.Instance);

        var result = await service.SincronizarVentasOfflineAsync([BuildSale(tenantId, operationId)]);

        var item = Assert.Single(result.Resultados);
        Assert.True(item.Succeeded);
        Assert.Equal(fixture.InvoiceId, item.FacturaId);
        Assert.Equal("001-001-000000007", item.NumeroComprobante);
        Assert.Equal(1, await fixture.Db.Facturas.IgnoreQueryFilters().CountAsync(invoice => invoice.EmpresaId == tenantId));
    }

    [Fact]
    public async Task OperacionDeOtraEmpresaNoSeReutilizaComoFacturaDelTenantActivo()
    {
        var activeTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        await using var fixture = await CreateFixtureAsync(activeTenantId, operationId, otherTenantId);
        var service = new OfflineSyncService(fixture.Db, null!, fixture.Tenant, NullLogger<OfflineSyncService>.Instance);

        var result = await service.SincronizarVentasOfflineAsync([BuildSale(activeTenantId, operationId)]);

        var item = Assert.Single(result.Resultados);
        Assert.False(item.Succeeded);
        Assert.Null(item.FacturaId);
        Assert.NotEqual(fixture.InvoiceId, item.FacturaId);
        Assert.Equal(1, await fixture.Db.Facturas.IgnoreQueryFilters().CountAsync(invoice => invoice.EmpresaId == otherTenantId));
    }

    [Fact]
    public async Task RechazaEmpresaVaciaAntesDeConsultarOEmitir()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.Empty };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        var service = new OfflineSyncService(db, null!, tenant, NullLogger<OfflineSyncService>.Instance);

        var result = await service.SincronizarVentasOfflineAsync([BuildSale(Guid.Empty, Guid.NewGuid())]);

        var item = Assert.Single(result.Resultados);
        Assert.False(item.Succeeded);
        Assert.Equal("ErrorValidacion", item.Estado);
        Assert.Contains("empresa activa", item.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SincronizacionConservaEmpresaDescuentoYDespachaAlFlujoNormalDeFactura()
    {
        var empresaId = Guid.NewGuid();
        var bodegaId = Guid.NewGuid();
        var productoId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = empresaId, IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        db.Productos.Add(new ProductoEntity
        {
            Id = productoId,
            EmpresaId = empresaId,
            Codigo = "P-1",
            Nombre = "Producto de prueba",
            PrecioVenta = 10m,
            PorcentajeIva = 15m,
            ControlaStock = true,
            IsActive = true
        });
        db.ProductosBodega.Add(new ProductoBodegaEntity
        {
            EmpresaId = empresaId,
            ProductoId = productoId,
            BodegaId = bodegaId,
            StockActual = 5m,
            RowVersion = [1]
        });
        db.EmpresaPuntosEmision.Add(new EmpresaPuntoEmisionEntity
        {
            Id = Guid.NewGuid(),
            EmpresaEmisoraId = empresaId,
            BodegaId = bodegaId,
            Establecimiento = "001",
            PuntoEmision = "001"
        });
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;

        var emitter = new RecordingFacturacionUseCase();
        var service = new OfflineSyncService(db, emitter, tenant, NullLogger<OfflineSyncService>.Instance);
        var sale = new VentaOfflineQueueDto
        {
            LocalQueueId = operationId,
            EmpresaId = empresaId,
            ClienteId = Guid.NewGuid(),
            BodegaId = bodegaId,
            Establecimiento = "001",
            PuntoEmision = "001",
            FormaPago = "01",
            TotalEstimado = 9.2m,
            Items = [new VentaOfflineDetalleDto
            {
                ProductoId = productoId,
                Cantidad = 1m,
                PrecioUnitario = 10m,
                Descuento = 2m
            }]
        };

        var result = await service.SincronizarVentasOfflineAsync([sale]);

        Assert.True(Assert.Single(result.Resultados).Succeeded);
        Assert.Equal(operationId, emitter.LastRequest?.OfflineOperacionId);
        Assert.Equal(2m, Assert.Single(emitter.LastRequest!.Items).Descuento);
    }

    [Fact]
    public void ModeloDeclaraClaveIdempotenteUnicaPorEmpresa()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.NewGuid() };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new TestDeIaDbContext(options, tenant);
        var operationIndex = Assert.Single(
            db.Model.FindEntityType(typeof(FacturaEntity))!.GetIndexes(),
            index => index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(FacturaEntity.EmpresaId), nameof(FacturaEntity.OfflineOperacionId)]));

        Assert.True(operationIndex.IsUnique);
        Assert.Contains("OfflineOperacionId", operationIndex.GetFilter(), StringComparison.Ordinal);
    }

    private static async Task<Fixture> CreateFixtureAsync(Guid activeTenantId, Guid operationId, Guid? invoiceTenantId = null)
    {
        var tenant = new TenantContextAccessor { EmpresaId = activeTenantId, IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new TestDeIaDbContext(options, tenant);
        var invoiceId = Guid.NewGuid();
        db.Facturas.Add(new FacturaEntity
        {
            Id = invoiceId,
            EmpresaId = invoiceTenantId ?? activeTenantId,
            OfflineOperacionId = operationId,
            Secuencial = 7,
            Establecimiento = "001",
            PuntoEmision = "001",
            Estado = FacturaEstado.NO_FIRMADO
        });
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        tenant.EmpresaId = activeTenantId;
        return new Fixture(db, tenant, invoiceId);
    }

    private static VentaOfflineQueueDto BuildSale(Guid empresaId, Guid operationId) => new()
    {
        LocalQueueId = operationId,
        EmpresaId = empresaId,
        ClienteId = Guid.NewGuid(),
        BodegaId = Guid.NewGuid(),
        Establecimiento = "001",
        PuntoEmision = "001",
        FormaPago = "01",
        Items = [new VentaOfflineDetalleDto
        {
            ProductoId = Guid.NewGuid(),
            Cantidad = 1,
            PrecioUnitario = 10,
            Descuento = 1
        }]
    };

    private sealed class Fixture(TestDeIaDbContext db, TenantContextAccessor tenant, Guid invoiceId) : IAsyncDisposable
    {
        public TestDeIaDbContext Db { get; } = db;
        public TenantContextAccessor Tenant { get; } = tenant;
        public Guid InvoiceId { get; } = invoiceId;

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private sealed class RecordingFacturacionUseCase : IFacturacionUseCase
    {
        public EmitirFacturaRequest? LastRequest { get; private set; }

        public Task<FacturaEmissionResponse> EmitirFacturaAsync(EmitirFacturaRequest request, CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return Task.FromResult(new FacturaEmissionResponse
            {
                FacturaId = Guid.NewGuid(),
                Estado = "NO_FIRMADO",
                NumeroComprobante = "001-001-000000001",
                Mensaje = "Factura en cola de firma."
            });
        }

        public Task<PagedResultResponse<PosClienteResponse>> SearchClientesAsync(string term, int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResultResponse<PosProductoResponse>> SearchProductosAsync(string term, int skip, int take, Guid? bodegaId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PosPuntoEmisionResponse>> GetPuntosEmisionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PosOperadorResponse>> GetOperadoresAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResultResponse<FacturaMonitorResponse>> GetMonitorAsync(string? term, string? tipoDocumentoId, string? estadoSriId, DateTimeOffset fechaDesde, DateTimeOffset fechaHasta, int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
