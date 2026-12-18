using Microsoft.Data.Sqlite;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Facturacion.Ports.In;
using TestDeIa.Application.Modules.Proformas.Ports.In;
using TestDeIa.Application.Modules.Security.Ports.Out;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Domain.Modules.Proformas.Enums;
using TestDeIa.Infrastructure.Adapters.Out.Proformas;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Requests.Facturacion;
using TestDeIa.Shared.Requests.Proformas;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Facturacion;
using TestDeIa.Tests.Saas;

namespace TestDeIa.Tests.Proformas;

public sealed class ProformaIntegrityTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper output;

    public ProformaIntegrityTests(Xunit.Abstractions.ITestOutputHelper output) => this.output = output;

    [Fact]
    public async Task QuerySearchesByCustomerAndStatusAndReturnsTenantScopedFriendlyNames()
    {
        var data = await CreateInMemoryQueryDataAsync();
        var service = CreateService(data.Db, data.Tenant, data.UserId, new ThrowingFacturacionUseCase());

        var byCustomer = await service.GetPagedAsync("Cliente Uno", 0, 10);
        var byStatus = await service.GetPagedAsync("Pendiente", 0, 10);

        var result = Assert.Single(byCustomer.Items);
        Assert.Equal(data.CompanyA, result.EmpresaId);
        Assert.Equal("Cliente Uno", result.ClienteNombre);
        Assert.Equal("Bodega Norte", result.BodegaNombre);
        Assert.Equal("Producto Alpha", Assert.Single(result.Detalles).ProductoNombre);
        Assert.Equal("SKU-A", result.Detalles.Single().ProductoCodigo);
        Assert.Equal(result.Id, Assert.Single(byStatus.Items).Id);
        Assert.Equal(1, byCustomer.TotalCount);
    }

    [Fact]
    public async Task CreateAndUpdateCannotSetFacturadaOutsideConversion()
    {
        var data = await CreateInMemoryQueryDataAsync();
        var service = CreateService(data.Db, data.Tenant, data.UserId, new ThrowingFacturacionUseCase());
        var request = ValidRequest(data);
        request.Estado = (int)EstadoProforma.Facturada;

        var createError = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(request));
        Assert.Contains("solo puede crearse", createError.Message, StringComparison.OrdinalIgnoreCase);

        var updateError = await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(data.ProformaId, request));
        Assert.Contains("transición", updateError.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(EstadoProforma.Pendiente, (await data.Db.Proformas.SingleAsync(item => item.Id == data.ProformaId)).Estado);
        Assert.Null(await data.Db.Proformas.Where(item => item.EmpresaId == data.CompanyA).Select(item => item.FacturaId).SingleAsync());
    }

    [Fact]
    public async Task ConversionRevalidaStockYConservaPrecioPactado()
    {
        await using var fixture = await SqliteFixture.CreateAsync();
        var billing = new PersistingFacturacionUseCase(fixture.Db, fixture.CompanyId, fixture.WarehouseId, fixture.CustomerId, fixture.UserId);
        var service = CreateService(fixture.Db, fixture.Tenant, fixture.UserId, billing);
        var product = await fixture.Db.Productos.IgnoreQueryFilters().SingleAsync(x => x.Id == fixture.ProductId);
        product.ControlaStock = true; product.PrecioVenta = 99;
        await fixture.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<StockInsuficienteException>(() => service.ConvertirProformaAFacturaAsync(ConversionRequest(fixture, fixture.PointId)));
        Assert.Null(billing.LastRequest);
        product.ControlaStock = false;
        await fixture.Db.SaveChangesAsync();
        await service.ConvertirProformaAFacturaAsync(ConversionRequest(fixture, fixture.PointId));
        Assert.Equal(10m, Assert.Single(billing.LastRequest!.Items).PrecioUnitarioOverride);
    }

    [Fact]
    public async Task ConversionCommitsInvoiceAndProformaTogether_AndSecondAttemptCannotDuplicate()
    {
        await using var fixture = await SqliteFixture.CreateAsync();
        var fakeBilling = new PersistingFacturacionUseCase(fixture.Db, fixture.CompanyId, fixture.WarehouseId, fixture.CustomerId, fixture.UserId);
        var service = CreateService(fixture.Db, fixture.Tenant, fixture.UserId, fakeBilling);

        var conversion = Stopwatch.StartNew();
        var result = await service.ConvertirProformaAFacturaAsync(ConversionRequest(fixture, fixture.PointId));
        conversion.Stop();

        var saved = await fixture.Db.Proformas.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.Id == fixture.ProformaId && item.EmpresaId == fixture.CompanyId);
        Assert.Equal(EstadoProforma.Facturada, saved.Estado);
        Assert.Equal(result.FacturaId, saved.FacturaId);
        Assert.Equal(fixture.UserId, Assert.Single(fakeBilling.LastRequest!.Items).UsuarioIdOperador);
        Assert.Equal(11.5m, fakeBilling.LastRequest.MontoRecibido);
        Assert.Equal(0m, fakeBilling.LastRequest.VueltoEntregado);
        Assert.Equal(1, await fixture.Db.Facturas.IgnoreQueryFilters().CountAsync(item => item.EmpresaId == fixture.CompanyId));
        output.WriteLine($"Conversión proforma→factura (fixture SQLite): duracionTotalMs={conversion.Elapsed.TotalMilliseconds:F2}; facturasCreadas=1; proformaFacturada={saved.Estado == EstadoProforma.Facturada}.");

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConvertirProformaAFacturaAsync(ConversionRequest(fixture, fixture.PointId)));
        Assert.Equal(1, await fixture.Db.Facturas.IgnoreQueryFilters().CountAsync(item => item.EmpresaId == fixture.CompanyId));
    }

    [Fact]
    public async Task ConversionRejectsWarehouseIdWhenEmissionPointIdIsRequired()
    {
        await using var fixture = await SqliteFixture.CreateAsync();
        var billing = new PersistingFacturacionUseCase(fixture.Db, fixture.CompanyId, fixture.WarehouseId, fixture.CustomerId, fixture.UserId);
        var service = CreateService(fixture.Db, fixture.Tenant, fixture.UserId, billing);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConvertirProformaAFacturaAsync(ConversionRequest(fixture, fixture.WarehouseId)));

        Assert.Contains("punto de emision seleccionado no esta disponible", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await fixture.Db.Facturas.IgnoreQueryFilters().Where(item => item.EmpresaId == fixture.CompanyId).ToListAsync());
        Assert.Equal(EstadoProforma.Pendiente,
            (await fixture.Db.Proformas.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.Id == fixture.ProformaId)).Estado);
    }

    [Fact]
    public async Task ConversionRequiresOperatorForEveryServiceLine()
    {
        await using var fixture = await SqliteFixture.CreateAsync();
        var billing = new PersistingFacturacionUseCase(fixture.Db, fixture.CompanyId, fixture.WarehouseId, fixture.CustomerId, fixture.UserId);
        var service = CreateService(fixture.Db, fixture.Tenant, fixture.UserId, billing);
        var request = ConversionRequest(fixture, fixture.PointId);
        request.OperadoresServicios = Array.Empty<ConvertirProformaOperadorRequest>();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConvertirProformaAFacturaAsync(request));

        Assert.Contains("operador que realizó cada servicio", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await fixture.Db.Facturas.IgnoreQueryFilters().Where(item => item.EmpresaId == fixture.CompanyId).ToListAsync());
    }

    [Fact]
    public async Task FailureAfterInvoiceInsertRollsBackBothInvoiceAndProformaState()
    {
        await using var fixture = await SqliteFixture.CreateAsync();
        var failingBilling = new PersistingFacturacionUseCase(fixture.Db, fixture.CompanyId, fixture.WarehouseId, fixture.CustomerId, fixture.UserId,
            async cancellationToken => await fixture.Db.Proformas
                .Where(item => item.Id == fixture.ProformaId && item.EmpresaId == fixture.CompanyId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Estado, EstadoProforma.Anulada), cancellationToken));
        var service = CreateService(fixture.Db, fixture.Tenant, fixture.UserId, failingBilling);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConvertirProformaAFacturaAsync(ConversionRequest(fixture, fixture.PointId)));

        Assert.Equal(EstadoProforma.Pendiente, (await fixture.Db.Proformas.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.Id == fixture.ProformaId)).Estado);
        Assert.Empty(await fixture.Db.Facturas.IgnoreQueryFilters().Where(item => item.EmpresaId == fixture.CompanyId).ToListAsync());
    }

    [SqlQuotaFact]
    public async Task ConcurrentSqlConversionsOfSameProformaCreateExactlyOneInvoice()
    {
        await using var fixture = await SqlServerFixture.CreateAsync();
        var elapsed = Stopwatch.StartNew();
        var conversions = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            await using var db = fixture.Open();
            var tenant = new TenantContextAccessor { EmpresaId = fixture.CompanyId, UserId = fixture.UserId };
            var billing = new PersistingFacturacionUseCase(db, fixture.CompanyId, fixture.WarehouseId, fixture.CustomerId, fixture.UserId);
            var service = CreateService(db, tenant, fixture.UserId, billing);
            try
            {
                var result = await service.ConvertirProformaAFacturaAsync(fixture.ConversionRequest());
                return result.FacturaId;
            }
            catch (InvalidOperationException)
            {
                return (Guid?)null;
            }
        }));
        elapsed.Stop();

        Assert.Single(conversions, id => id.HasValue);
        await using var verify = fixture.Open();
        var saved = await verify.Proformas.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(item => item.Id == fixture.ProformaId && item.EmpresaId == fixture.CompanyId);
        Assert.Equal(EstadoProforma.Facturada, saved.Estado);
        Assert.NotNull(saved.FacturaId);
        Assert.Equal(1, await verify.Facturas.IgnoreQueryFilters().CountAsync(item => item.EmpresaId == fixture.CompanyId));
        output.WriteLine($"Conversión proforma concurrente SQL Server: solicitudes=2; facturasCreadas=1; duracionTotalMs={elapsed.Elapsed.TotalMilliseconds:F2}.");
    }

    private static ProformaService CreateService(TestDeIaDbContext db, TenantContextAccessor tenant, Guid userId, IFacturacionUseCase billing) =>
        new(db, tenant, new CurrentUser(userId, tenant.EmpresaId!.Value), billing, NullLogger<ProformaService>.Instance);

    private static ConvertirProformaAFacturaDto ConversionRequest(SqliteFixture fixture, Guid pointId) => new()
    {
        ProformaId = fixture.ProformaId,
        PuntoEmisionId = pointId,
        FormaPagoId = "01",
        MontoRecibido = 11.5m,
        VueltoEntregado = 0m,
        OperadoresServicios = [new ConvertirProformaOperadorRequest { ProformaDetalleId = fixture.DetailId, UsuarioIdOperador = fixture.UserId }]
    };

    private static ProformaRequest ValidRequest(QueryData data) => new()
    {
        ClienteId = data.CustomerId,
        UsuarioId = data.UserId,
        BodegaId = data.WarehouseId,
        Estado = (int)EstadoProforma.Pendiente,
        Detalles = [new ProformaDetalleRequest { ProductoId = data.ProductId, Cantidad = 1, PrecioUnitario = 10, Descuento = 0, TarifaIVA = 15 }]
    };

    private static async Task<QueryData> CreateInMemoryQueryDataAsync()
    {
        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"proforma-query-{Guid.NewGuid():N}")
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var refsA = CreateReferences(companyA, "A");
        var refsB = CreateReferences(companyB, "B");
        var tenant = new TenantContextAccessor { EmpresaId = companyA, UserId = refsA.User.Id };
        var db = new TestDeIaDbContext(options, tenant);
        var proformaId = Guid.NewGuid();
        db.EmpresasEmisoras.AddRange(new EmpresaEmisoraEntity { Id = companyA }, new EmpresaEmisoraEntity { Id = companyB });
        db.Personas.AddRange(refsA.Person, refsB.Person);
        db.Clientes.AddRange(refsA.Customer, refsB.Customer);
        db.Bodegas.AddRange(refsA.Warehouse, refsB.Warehouse);
        db.SecurityUsers.AddRange(refsA.User, refsB.User);
        db.SecurityUserEmpresas.AddRange(
            new SecurityUserEmpresaEntity { SecurityUserId = refsA.User.Id, EmpresaId = companyA, IsDefault = true, CreatedAt = DateTimeOffset.UtcNow },
            new SecurityUserEmpresaEntity { SecurityUserId = refsB.User.Id, EmpresaId = companyB, IsDefault = true, CreatedAt = DateTimeOffset.UtcNow });
        db.Productos.AddRange(refsA.Product, refsB.Product);
        db.Proformas.AddRange(
            new ProformaEntity
            {
                Id = proformaId, EmpresaId = companyA, ClienteId = refsA.Customer.PersonaId, UsuarioId = refsA.User.Id, BodegaId = refsA.Warehouse.Id,
                Secuencial = "000000101", FechaEmision = DateTimeOffset.UtcNow, Estado = EstadoProforma.Pendiente, CreatedAt = DateTimeOffset.UtcNow,
                Detalles = [new ProformaDetalleEntity { Id = Guid.NewGuid(), ProductoId = refsA.Product.Id, Cantidad = 1, PrecioUnitario = 10, TarifaIVA = 15, ValorIVA = 1.5m, Subtotal = 10 }]
            },
            new ProformaEntity
            {
                Id = Guid.NewGuid(), EmpresaId = companyB, ClienteId = refsB.Customer.PersonaId, UsuarioId = refsB.User.Id, BodegaId = refsB.Warehouse.Id,
                Secuencial = "000000202", FechaEmision = DateTimeOffset.UtcNow, Estado = EstadoProforma.Pendiente, CreatedAt = DateTimeOffset.UtcNow
            });
        await db.SaveChangesAsync();
        return new QueryData(db, tenant, companyA, proformaId, refsA.Customer.PersonaId, refsA.User.Id, refsA.Warehouse.Id, refsA.Product.Id);
    }

    private static References CreateReferences(Guid companyId, string suffix)
    {
        var userId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        var person = new PersonaEntity
        {
            Id = personId, EmpresaId = companyId, TipoIdentificacion = "05", Identificacion = $"ID-{suffix}",
            RazonSocialONombresCompletos = suffix == "A" ? "Cliente Uno" : "Cliente Dos", DireccionPrincipal = "Direccion", IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        return new References(
            person,
            new ClienteEntity { PersonaId = personId, EmpresaId = companyId, Persona = person, TipoCliente = "Natural", EstadoCredito = "Activo", IsActive = true, CreatedAt = DateTimeOffset.UtcNow, UsuarioCreacionId = userId },
            new BodegaEntity { Id = Guid.NewGuid(), EmpresaId = companyId, Codigo = $"B-{suffix}", Nombre = suffix == "A" ? "Bodega Norte" : "Bodega Sur", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
            new SecurityUserEntity { Id = userId, EmpresaId = companyId, PersonaId = personId, Persona = person, UserName = $"user-{suffix}", NormalizedUserName = $"USER-{suffix}", DisplayName = $"Usuario {suffix}", Email = $"u{suffix}@example.test", NormalizedEmail = $"U{suffix}@EXAMPLE.TEST", PasswordHash = "hash", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
            new ProductoEntity { Id = Guid.NewGuid(), EmpresaId = companyId, Codigo = $"SKU-{suffix}", Nombre = suffix == "A" ? "Producto Alpha" : "Producto Beta", UnidadMedida = "Unidad", CodigoIva = "4", PorcentajeIva = 15, PrecioVenta = 10, IsActive = true, ControlaStock = false, CreatedAt = DateTimeOffset.UtcNow });
    }

    private sealed record QueryData(TestDeIaDbContext Db, TenantContextAccessor Tenant, Guid CompanyA, Guid ProformaId, Guid CustomerId, Guid UserId, Guid WarehouseId, Guid ProductId);
    private sealed record References(PersonaEntity Person, ClienteEntity Customer, BodegaEntity Warehouse, SecurityUserEntity User, ProductoEntity Product);

    private sealed class CurrentUser(Guid userId, Guid companyId) : ICurrentUserAccessor
    {
        public Guid? GetUserId() => userId;
        public Guid GetRequiredUserId() => userId;
        public Guid GetRequiredEmpresaId() => companyId;
    }

    private sealed class ThrowingFacturacionUseCase : IFacturacionUseCase
    {
        public Task<PagedResultResponse<PosClienteResponse>> SearchClientesAsync(string term, int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResultResponse<PosProductoResponse>> SearchProductosAsync(string term, int skip, int take, Guid? bodegaId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PosPuntoEmisionResponse>> GetPuntosEmisionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PosOperadorResponse>> GetOperadoresAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<FacturaEmissionResponse> EmitirFacturaAsync(EmitirFacturaRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResultResponse<FacturaMonitorResponse>> GetMonitorAsync(string? term, string? tipoDocumentoId, string? estadoSriId, DateTimeOffset fechaDesde, DateTimeOffset fechaHasta, int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class PersistingFacturacionUseCase(
        TestDeIaDbContext db, Guid companyId, Guid warehouseId, Guid customerId, Guid userId,
        Func<CancellationToken, Task<int>>? beforeReturn = null) : IFacturacionUseCase
    {
        public EmitirFacturaRequest? LastRequest { get; private set; }

        public Task<PagedResultResponse<PosClienteResponse>> SearchClientesAsync(string term, int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResultResponse<PosProductoResponse>> SearchProductosAsync(string term, int skip, int take, Guid? bodegaId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PosPuntoEmisionResponse>> GetPuntosEmisionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PosOperadorResponse>> GetOperadoresAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResultResponse<FacturaMonitorResponse>> GetMonitorAsync(string? term, string? tipoDocumentoId, string? estadoSriId, DateTimeOffset fechaDesde, DateTimeOffset fechaHasta, int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public async Task<FacturaEmissionResponse> EmitirFacturaAsync(EmitirFacturaRequest request, CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            var id = Guid.NewGuid();
            db.Facturas.Add(new FacturaEntity
            {
                Id = id, EmpresaId = companyId, ClienteId = customerId, UsuarioId = userId, BodegaId = warehouseId,
                Secuencial = Random.Shared.Next(1, 999999), Establecimiento = request.Establecimiento, PuntoEmision = request.PuntoEmision,
                RucEmisor = "0990000000001", RazonSocialEmisor = "Empresa", DireccionMatrizEmisor = "Direccion", AmbienteSri = "PRUEBAS",
                TipoEmision = "NORMAL", ClienteTipoIdentificacion = "05", ClienteIdentificacion = "1234567890", ClienteNombre = "Cliente",
                FormaPago = "Efectivo", FormaPagoSriCodigo = "01", Estado = FacturaEstado.NO_FIRMADO, ClaveAcceso = Guid.NewGuid().ToString("N").PadRight(49, '1')[..49],
                FechaEmision = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            if (beforeReturn is not null) await beforeReturn(cancellationToken);
            return new FacturaEmissionResponse { FacturaId = id, Estado = "NO_FIRMADO", Secuencial = 1 };
        }
    }

    private sealed class SqlServerFixture : IAsyncDisposable
    {
        private readonly string connectionString = Environment.GetEnvironmentVariable("EASYMARKET_TEST_SQL")!;
        public Guid CompanyId { get; } = Guid.NewGuid();
        public Guid CustomerId { get; } = Guid.NewGuid();
        public Guid UserId { get; } = Guid.NewGuid();
        public Guid WarehouseId { get; } = Guid.NewGuid();
        public Guid ProductId { get; } = Guid.NewGuid();
        public Guid PointId { get; } = Guid.NewGuid();
        public Guid ProformaId { get; } = Guid.NewGuid();
        public Guid DetailId { get; } = Guid.NewGuid();

        public TestDeIaDbContext Open()
        {
            var tenant = new TenantContextAccessor { EmpresaId = CompanyId, UserId = UserId, IsSystemContext = true };
            return new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>().UseSqlServer(connectionString).Options, tenant);
        }

        public ConvertirProformaAFacturaDto ConversionRequest() => new()
        {
            ProformaId = ProformaId,
            PuntoEmisionId = PointId,
            FormaPagoId = "01",
            MontoRecibido = 11.5m,
            VueltoEntregado = 0m,
            OperadoresServicios = [new ConvertirProformaOperadorRequest { ProformaDetalleId = DetailId, UsuarioIdOperador = UserId }]
        };

        public static async Task<SqlServerFixture> CreateAsync()
        {
            var fixture = new SqlServerFixture();
            await using var db = fixture.Open();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var now = DateTimeOffset.UtcNow;
            var customerPerson = new PersonaEntity
            {
                Id = fixture.CustomerId, EmpresaId = fixture.CompanyId, TipoIdentificacion = "05", Identificacion = $"C{fixture.CompanyId:N}"[..13],
                RazonSocialONombresCompletos = "Cliente concurrencia", DireccionPrincipal = "Guayaquil", IsActive = true, CreatedAt = now
            };
            var userPersonId = Guid.NewGuid();
            var userPerson = new PersonaEntity
            {
                Id = userPersonId, EmpresaId = fixture.CompanyId, TipoIdentificacion = "05", Identificacion = $"U{fixture.CompanyId:N}"[..13],
                RazonSocialONombresCompletos = "Usuario concurrencia", DireccionPrincipal = "Guayaquil", IsActive = true, CreatedAt = now
            };
            db.EmpresasEmisoras.Add(new EmpresaEmisoraEntity
            {
                Id = fixture.CompanyId, Ruc = Random.Shared.NextInt64(1000000000000, 9999999999999).ToString(), RazonSocial = "TEST-PROFORMA-" + fixture.CompanyId.ToString("N"),
                DireccionMatriz = "Guayaquil", Establecimiento = "001", PuntoEmision = "001", AmbienteSri = "PRUEBAS", TipoEmision = "NORMAL", IsActive = true, CreatedAt = now
            });
            db.Personas.AddRange(customerPerson, userPerson);
            db.Clientes.Add(new ClienteEntity
            {
                PersonaId = fixture.CustomerId, EmpresaId = fixture.CompanyId, Persona = customerPerson, TipoCliente = "Natural", EstadoCredito = "Activo",
                IsActive = true, CreatedAt = now, UsuarioCreacionId = fixture.UserId
            });
            db.SecurityUsers.Add(new SecurityUserEntity
            {
                Id = fixture.UserId, EmpresaId = fixture.CompanyId, PersonaId = userPersonId, Persona = userPerson,
                UserName = $"test-{fixture.CompanyId:N}", NormalizedUserName = $"TEST-{fixture.CompanyId:N}", DisplayName = "Usuario concurrencia",
                Email = $"{fixture.CompanyId:N}@example.test", NormalizedEmail = $"{fixture.CompanyId:N}@EXAMPLE.TEST", PasswordHash = "test-hash", IsActive = true, CreatedAt = now
            });
            db.Bodegas.Add(new BodegaEntity { Id = fixture.WarehouseId, EmpresaId = fixture.CompanyId, Codigo = "001", Nombre = "Bodega concurrencia", IsActive = true, CreatedAt = now });
            db.Productos.Add(new ProductoEntity
            {
                Id = fixture.ProductId, EmpresaId = fixture.CompanyId, Codigo = "SVC-" + fixture.ProductId.ToString("N")[..8], Nombre = "Servicio de prueba",
                UnidadMedida = "Unidad", NaturalezaItem = "Servicio", CodigoIva = "4", PorcentajeIva = 15, PrecioVenta = 10, IsActive = true, ControlaStock = false, CreatedAt = now
            });
            db.EmpresaPuntosEmision.Add(new EmpresaPuntoEmisionEntity
            {
                Id = fixture.PointId, EmpresaEmisoraId = fixture.CompanyId, BodegaId = fixture.WarehouseId, Establecimiento = "001", PuntoEmision = "001", IsDefault = true
            });
            db.Proformas.Add(new ProformaEntity
            {
                Id = fixture.ProformaId, EmpresaId = fixture.CompanyId, ClienteId = fixture.CustomerId, UsuarioId = fixture.UserId, BodegaId = fixture.WarehouseId,
                Secuencial = "000000001", FechaEmision = now, Estado = EstadoProforma.Pendiente, SubtotalSinImpuestos = 10m, SubtotalIVA = 1.5m, Total = 11.5m, CreatedAt = now,
                Detalles = [new ProformaDetalleEntity { Id = fixture.DetailId, ProductoId = fixture.ProductId, Cantidad = 1, PrecioUnitario = 10, TarifaIVA = 15, ValorIVA = 1.5m, Subtotal = 10 }]
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return fixture;
        }

        public async ValueTask DisposeAsync()
        {
            await using var db = Open();
            await using var transaction = await db.Database.BeginTransactionAsync();
            await db.ProformaDetalles.IgnoreQueryFilters().Where(item => item.Proforma.EmpresaId == CompanyId).ExecuteDeleteAsync();
            await db.Proformas.IgnoreQueryFilters().Where(item => item.EmpresaId == CompanyId).ExecuteDeleteAsync();
            var invoices = db.Facturas.IgnoreQueryFilters().Where(item => item.EmpresaId == CompanyId).Select(item => item.Id);
            await db.FacturaSriEventos.IgnoreQueryFilters().Where(item => invoices.Contains(item.FacturaId)).ExecuteDeleteAsync();
            await db.Facturas.IgnoreQueryFilters().Where(item => item.EmpresaId == CompanyId).ExecuteDeleteAsync();
            await db.EmpresaPuntosEmision.IgnoreQueryFilters().Where(item => item.EmpresaEmisoraId == CompanyId).ExecuteDeleteAsync();
            await db.Clientes.IgnoreQueryFilters().Where(item => item.EmpresaId == CompanyId).ExecuteDeleteAsync();
            await db.Bodegas.IgnoreQueryFilters().Where(item => item.EmpresaId == CompanyId).ExecuteDeleteAsync();
            await db.Productos.IgnoreQueryFilters().Where(item => item.EmpresaId == CompanyId).ExecuteDeleteAsync();
            await db.SecurityUsers.IgnoreQueryFilters().Where(item => item.EmpresaId == CompanyId).ExecuteDeleteAsync();
            await db.Personas.IgnoreQueryFilters().Where(item => item.EmpresaId == CompanyId).ExecuteDeleteAsync();
            await db.EmpresasEmisoras.IgnoreQueryFilters().Where(item => item.Id == CompanyId).ExecuteDeleteAsync();
            await transaction.CommitAsync();
        }
    }

    private sealed class SqliteFixture : IAsyncDisposable
    {
        private readonly SqliteConnection connection;
        public TestDeIaDbContext Db { get; }
        public TenantContextAccessor Tenant { get; }
        public Guid CompanyId { get; } = Guid.NewGuid();
        public Guid CustomerId { get; } = Guid.NewGuid();
        public Guid UserId { get; } = Guid.NewGuid();
        public Guid WarehouseId { get; } = Guid.NewGuid();
        public Guid ProductId { get; } = Guid.NewGuid();
        public Guid ProformaId { get; } = Guid.NewGuid();
        public Guid PointId { get; } = Guid.NewGuid();
        public Guid DetailId { get; } = Guid.NewGuid();

        private SqliteFixture(SqliteConnection connection)
        {
            this.connection = connection;
            Tenant = new TenantContextAccessor { EmpresaId = CompanyId, UserId = UserId };
            var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
                .UseSqlite(connection)
                .ReplaceService<IModelCustomizer, SqliteTestModelCustomizer>()
                .Options;
            Db = new TestDeIaDbContext(options, Tenant);
        }

        public static async Task<SqliteFixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var fixture = new SqliteFixture(connection);
            await fixture.Db.Database.EnsureCreatedAsync();
            var person = new PersonaEntity
            {
                Id = fixture.CustomerId, EmpresaId = fixture.CompanyId, TipoIdentificacion = "05", Identificacion = "0921234567",
                RazonSocialONombresCompletos = "Cliente prueba", DireccionPrincipal = "Guayaquil", IsActive = true, CreatedAt = DateTimeOffset.UtcNow
            };
            var userPersonId = Guid.NewGuid();
            var userPerson = new PersonaEntity
            {
                Id = userPersonId, EmpresaId = fixture.CompanyId, TipoIdentificacion = "05", Identificacion = "ADMIN1",
                RazonSocialONombresCompletos = "Usuario prueba", DireccionPrincipal = "Guayaquil", IsActive = true, CreatedAt = DateTimeOffset.UtcNow
            };
            fixture.Db.EmpresasEmisoras.Add(new EmpresaEmisoraEntity
            {
                Id = fixture.CompanyId, OwnerUserId = fixture.UserId, Ruc = "0990000000001", RazonSocial = "Empresa prueba", DireccionMatriz = "Guayaquil",
                Establecimiento = "001", PuntoEmision = "001", AmbienteSri = "PRUEBAS", TipoEmision = "NORMAL", IsActive = true, CreatedAt = DateTimeOffset.UtcNow
            });
            fixture.Db.Personas.AddRange(person, userPerson);
            fixture.Db.Clientes.Add(new ClienteEntity
            {
                PersonaId = fixture.CustomerId, EmpresaId = fixture.CompanyId, Persona = person, TipoCliente = "Natural", EstadoCredito = "Activo",
                IsActive = true, CreatedAt = DateTimeOffset.UtcNow, UsuarioCreacionId = fixture.UserId
            });
            fixture.Db.SecurityUsers.Add(new SecurityUserEntity
            {
                Id = fixture.UserId, EmpresaId = fixture.CompanyId, PersonaId = userPersonId, Persona = userPerson, UserName = $"admin-{fixture.CompanyId:N}", NormalizedUserName = $"ADMIN-{fixture.CompanyId:N}",
                DisplayName = "Usuario prueba", Email = "admin@example.test", NormalizedEmail = "ADMIN@EXAMPLE.TEST", PasswordHash = "hash", IsActive = true, CreatedAt = DateTimeOffset.UtcNow
            });
            fixture.Db.SecurityUserEmpresas.Add(new SecurityUserEmpresaEntity
            {
                SecurityUserId = fixture.UserId, EmpresaId = fixture.CompanyId, IsDefault = true, CreatedAt = DateTimeOffset.UtcNow
            });
            fixture.Db.Bodegas.Add(new BodegaEntity { Id = fixture.WarehouseId, EmpresaId = fixture.CompanyId, Codigo = "001", Nombre = "Bodega", IsActive = true, CreatedAt = DateTimeOffset.UtcNow });
            fixture.Db.Productos.Add(new ProductoEntity
            {
                Id = fixture.ProductId, EmpresaId = fixture.CompanyId, Codigo = "SKU", Nombre = "Producto", UnidadMedida = "Unidad", CodigoIva = "4",
                PorcentajeIva = 15, PrecioVenta = 10, IsActive = true, ControlaStock = false, CreatedAt = DateTimeOffset.UtcNow
            });
            fixture.Db.EmpresaPuntosEmision.Add(new EmpresaPuntoEmisionEntity
            {
                Id = fixture.PointId, EmpresaEmisoraId = fixture.CompanyId, BodegaId = fixture.WarehouseId, Establecimiento = "001", PuntoEmision = "001", IsDefault = true
            });
            fixture.Db.Proformas.Add(new ProformaEntity
            {
                Id = fixture.ProformaId, EmpresaId = fixture.CompanyId, ClienteId = fixture.CustomerId, UsuarioId = fixture.UserId, BodegaId = fixture.WarehouseId,
                Secuencial = "000000001", FechaEmision = DateTimeOffset.UtcNow, Estado = EstadoProforma.Pendiente,
                SubtotalSinImpuestos = 10m, SubtotalIVA = 1.5m, Total = 11.5m, CreatedAt = DateTimeOffset.UtcNow,
                Detalles = [new ProformaDetalleEntity { Id = fixture.DetailId, ProductoId = fixture.ProductId, Cantidad = 1, PrecioUnitario = 10, TarifaIVA = 15, ValorIVA = 1.5m, Subtotal = 10 }]
            });
            await fixture.Db.SaveChangesAsync();
            return fixture;
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}

public sealed class SqliteTestModelCustomizer(ModelCustomizerDependencies dependencies) : ModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        if (!string.Equals(context.Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal)) return;
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            if (property.GetColumnType()?.Contains("(max)", StringComparison.OrdinalIgnoreCase) == true)
                property.SetColumnType("TEXT");
        }
    }
}
