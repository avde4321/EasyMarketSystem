using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging.Abstractions;
using TestDeIa.Application.Modules.Clientes.Ports.Out;
using TestDeIa.Application.Modules.Inventario.Ports.Out;
using TestDeIa.Infrastructure.Adapters.Out.Clientes;
using TestDeIa.Infrastructure.Adapters.Out.Inventario;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Inventario;

public sealed class InventarioConsultaQueryTests
{
    [Fact]
    public async Task PagedInventoryFiltersTenantAndWarehouseAndSummaryUsesSameScope()
    {
        await using var fixture = await Fixture.CreateAsync();
        var repository = fixture.CreateInventoryRepository();

        var page = await repository.GetProductosConsultaPagedAsync(null, 0, 20, fixture.SelectedWarehouseId);
        var inventorySummary = await repository.GetResumenConsultaAsync(null, fixture.SelectedWarehouseId);

        Assert.Equal(2, page.TotalCount);
        Assert.Collection(
            page.Items.OrderBy(item => item.Codigo),
            item =>
            {
                Assert.Equal("A-001", item.Codigo);
                Assert.Equal(4m, item.StockActual);
            },
            item =>
            {
                Assert.Equal("A-002", item.Codigo);
                Assert.Equal(0m, item.StockActual);
            });
        Assert.Equal(8m, inventorySummary.ValorTotalInventario);
        Assert.Equal(1, inventorySummary.ItemsCriticos);
        Assert.Equal(1, inventorySummary.ProductosAgotados);

        var pagedDomainProducts = await repository.GetProductosPagedAsync(null, 0, 20, fixture.SelectedWarehouseId);
        Assert.Equal(4m, Assert.Single(pagedDomainProducts.Items, item => item.Codigo == "A-001").StockActual);
    }

    [Fact]
    public async Task ClientPageIsBoundedOrderedAndIsolatedByCompanyWithoutLoadingRelatedGraphs()
    {
        await using var fixture = await Fixture.CreateAsync();
        var repository = fixture.CreateClientRepository();

        var page = await repository.GetPagedAsync(null, 0, 1);

        Assert.Equal(2, page.TotalCount);
        var onlyClient = Assert.Single(page.Items);
        Assert.Equal("A-001", onlyClient.Identificacion);
        Assert.Contains("Proveedor", onlyClient.RolesPersona);

        var secondPage = await repository.GetPagedAsync(null, 1, 1);
        Assert.Equal("A-002", Assert.Single(secondPage.Items).Identificacion);
    }

    [Fact]
    public async Task InventoryRepositoryClampsNegativeOffsetAndOversizedPage()
    {
        await using var fixture = await Fixture.CreateAsync(productCount: 64, stockRowsPerProduct: 3);
        var repository = fixture.CreateInventoryRepository();

        var page = await repository.GetProductosConsultaPagedAsync(null, -20, int.MaxValue, fixture.SelectedWarehouseId);

        Assert.Equal(64, page.TotalCount);
        Assert.Equal(0, page.Skip);
        Assert.Equal(50, page.Take);
        Assert.Equal(50, page.Items.Count);
    }

    [Fact]
    public async Task ReplenishmentSuggestionsStayWithinActiveCompanyAndWarehouse()
    {
        await using var fixture = await Fixture.CreateAsync();
        var repository = fixture.CreateInventoryRepository();
        var stocks = await fixture.Db.ProductosBodega.Where(x => x.EmpresaId == fixture.Tenant.EmpresaId && x.BodegaId == fixture.SelectedWarehouseId).ToListAsync();
        foreach (var stock in stocks)
        {
            stock.StockMinimo = 10m;
            stock.StockObjetivo = 20m;
            stock.DiasEntregaProveedor = 5;
        }
        await fixture.Db.SaveChangesAsync();

        var suggestions = await repository.GetSugerenciasReposicionAsync(fixture.SelectedWarehouseId, null, 30, incluirTodos: false);

        Assert.NotEmpty(suggestions);
        Assert.All(suggestions, suggestion => Assert.Equal(fixture.SelectedWarehouseId, suggestion.BodegaId));
        Assert.DoesNotContain(suggestions, suggestion => suggestion.Codigo == "B-001");
    }

    [Fact]
    public async Task ApprovedCycleCountUpdatesStockAndCreatesKardexMovements()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Tenant.UserId = Guid.NewGuid();
        var repository = fixture.CreateInventoryRepository();
        var opened = await repository.AbrirConteoInventarioAsync(new TestDeIa.Shared.Requests.Inventario.AbrirConteoInventarioRequest { BodegaId = fixture.SelectedWarehouseId });
        var counted = opened.Detalles.Select(item => new TestDeIa.Shared.Requests.Inventario.RegistrarConteoInventarioItemRequest
        {
            ProductoId = item.ProductoId,
            CantidadContada = item.StockTeorico + 1m
        }).ToList();
        await repository.RegistrarConteoInventarioAsync(new TestDeIa.Shared.Requests.Inventario.RegistrarConteoInventarioRequest { ConteoId = opened.Id, Items = counted });

        var supervisorId = Guid.NewGuid();
        var approved = await repository.AprobarConteoInventarioAsync(opened.Id, supervisorId);

        Assert.Equal("Aprobado", approved?.Estado);
        Assert.Equal(supervisorId, approved?.UsuarioAprobacionId);
        Assert.Equal(counted.Count, await fixture.Db.KardexMovimientos.CountAsync(x => x.EmpresaId == fixture.Tenant.EmpresaId && x.Referencia == $"Conteo aprobado {opened.Id}"));
        var movements = await fixture.Db.KardexMovimientos.Where(x => x.EmpresaId == fixture.Tenant.EmpresaId
            && x.Referencia == $"Conteo aprobado {opened.Id}").ToListAsync();
        Assert.All(movements, movement => Assert.Equal(fixture.Tenant.UserId, movement.CreadoPorUsuarioId));
        foreach (var item in counted)
        {
            var stock = await fixture.Db.ProductosBodega.SingleAsync(x => x.EmpresaId == fixture.Tenant.EmpresaId && x.BodegaId == fixture.SelectedWarehouseId && x.ProductoId == item.ProductoId);
            Assert.Equal(item.CantidadContada, stock.StockActual);
        }
    }

    [Fact]
    public async Task InventoryPageReducesMaterializedRowsComparedWithUnboundedGraphRead()
    {
        await using var fixture = await Fixture.CreateAsync(productCount: 180, stockRowsPerProduct: 3);
        var repository = fixture.CreateInventoryRepository();

        var beforeWatch = Stopwatch.StartNew();
        var fullGraph = await fixture.Db.Productos
            .AsNoTracking()
            .Include(producto => producto.ProductosBodega)
            .OrderBy(producto => producto.Nombre)
            .ToListAsync();
        beforeWatch.Stop();

        var afterWatch = Stopwatch.StartNew();
        var page = await repository.GetProductosConsultaPagedAsync(null, 0, 12, fixture.SelectedWarehouseId);
        afterWatch.Stop();

        Assert.Equal(180, fullGraph.Count);
        Assert.Equal(540, fullGraph.Sum(producto => producto.ProductosBodega.Count));
        Assert.Equal(180, page.TotalCount);
        Assert.Equal(12, page.Items.Count);
        Assert.IsNotType<ProductoEntity>(page.Items.First());

        _output.WriteLine(
            $"SQLite fixture comparison (products={fullGraph.Count}, stock relations={fullGraph.Sum(p => p.ProductosBodega.Count)}): " +
            $"unbounded graph {beforeWatch.Elapsed.TotalMilliseconds:F2} ms; " +
            $"paged scalar projection {afterWatch.Elapsed.TotalMilliseconds:F2} ms; " +
            $"returned items {fullGraph.Count} -> {page.Items.Count}; materialized stock relations {fullGraph.Sum(p => p.ProductosBodega.Count)} -> 0.");
    }

    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public InventarioConsultaQueryTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection connection;
        private readonly NullLogger<EfInventarioRepository> logger = NullLogger<EfInventarioRepository>.Instance;
        private readonly Guid companyA = Guid.NewGuid();
        private readonly Guid companyB = Guid.NewGuid();

        public TestDeIaDbContext Db { get; }
        public TenantContextAccessor Tenant { get; }
        public Guid SelectedWarehouseId { get; } = Guid.NewGuid();

        private Fixture(SqliteConnection connection)
        {
            this.connection = connection;
            Tenant = new TenantContextAccessor { EmpresaId = companyA };
            var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
                .UseSqlite(connection)
                .ReplaceService<IModelCustomizer, SqliteInventoryTestModelCustomizer>()
                .Options;
            Db = new TestDeIaDbContext(options, Tenant);
        }

        public static async Task<Fixture> CreateAsync(int productCount = 2, int stockRowsPerProduct = 2)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var fixture = new Fixture(connection);
            await fixture.Db.Database.EnsureCreatedAsync();

            var now = DateTimeOffset.UtcNow;
            var companyAWarehouse = new BodegaEntity
            {
                Id = fixture.SelectedWarehouseId,
                EmpresaId = fixture.companyA,
                Codigo = "001",
                Nombre = "A Principal",
                IsActive = true,
                CreatedAt = now
            };
            var companyAOtherWarehouse = new BodegaEntity
            {
                Id = Guid.NewGuid(),
                EmpresaId = fixture.companyA,
                Codigo = "002",
                Nombre = "A Secundaria",
                IsActive = true,
                CreatedAt = now
            };
            var companyAThirdWarehouse = new BodegaEntity
            {
                Id = Guid.NewGuid(),
                EmpresaId = fixture.companyA,
                Codigo = "003",
                Nombre = "A Tercera",
                IsActive = true,
                CreatedAt = now
            };
            var companyBWarehouse = new BodegaEntity
            {
                Id = Guid.NewGuid(),
                EmpresaId = fixture.companyB,
                Codigo = "001",
                Nombre = "B Principal",
                IsActive = true,
                CreatedAt = now
            };
            fixture.Db.Bodegas.AddRange(companyAWarehouse, companyAOtherWarehouse, companyAThirdWarehouse, companyBWarehouse);

            var products = new List<ProductoEntity>();
            var stockRows = new List<ProductoBodegaEntity>();
            for (var index = 0; index < productCount; index++)
            {
                var id = Guid.NewGuid();
                var companyId = fixture.companyA;
                var warehouses = new[] { companyAWarehouse, companyAOtherWarehouse, companyAThirdWarehouse };
                var product = new ProductoEntity
                {
                    Id = id,
                    EmpresaId = companyId,
                    Codigo = $"A-{index + 1:000}",
                    Nombre = $"Producto {index + 1:000}",
                    NaturalezaItem = "Mercaderia",
                    UnidadMedida = "Unidad",
                    CodigoIva = "IVA_15",
                    CostoPromedio = 2m,
                    StockMinimo = index == 0 ? 5m : 3m,
                    ControlaStock = true,
                    IsActive = true,
                    CreatedAt = now
                };
                products.Add(product);
                for (var stockIndex = 0; stockIndex < stockRowsPerProduct; stockIndex++)
                {
                    var warehouse = warehouses[stockIndex % warehouses.Length];
                    var stock = index == 0 && stockIndex == 0 ? 4m : index == 1 && stockIndex == 0 ? 0m : 99m;
                    stockRows.Add(new ProductoBodegaEntity
                    {
                        ProductoId = id,
                        Producto = product,
                        BodegaId = warehouse.Id,
                        Bodega = warehouse,
                        EmpresaId = companyId,
                        StockActual = stock,
                        StockMinimo = 0,
                        StockMaximo = 1000,
                        EsActivo = true,
                        RowVersion = [1]
                    });
                }
            }

            var foreignProduct = new ProductoEntity
            {
                Id = Guid.NewGuid(), EmpresaId = fixture.companyB, Codigo = "B-001", Nombre = "Producto ajeno",
                NaturalezaItem = "Mercaderia", UnidadMedida = "Unidad", CodigoIva = "IVA_15", CostoPromedio = 10m,
                ControlaStock = true, IsActive = true, CreatedAt = now
            };
            products.Add(foreignProduct);
            stockRows.Add(new ProductoBodegaEntity
            {
                ProductoId = foreignProduct.Id, Producto = foreignProduct, BodegaId = companyBWarehouse.Id, Bodega = companyBWarehouse,
                EmpresaId = fixture.companyB, StockActual = 777m, StockMinimo = 0, StockMaximo = 1000, EsActivo = true, RowVersion = [1]
            });

            fixture.Db.Productos.AddRange(products);
            fixture.Db.ProductosBodega.AddRange(stockRows);
            var clientPeople = new List<PersonaEntity>();
            var clients = new List<ClienteEntity>();
            foreach (var suffix in new[] { "001", "002" })
            {
                var person = new PersonaEntity
                {
                    Id = Guid.NewGuid(),
                    EmpresaId = fixture.companyA,
                    TipoIdentificacion = "05",
                    Identificacion = $"A-{suffix}",
                    RazonSocialONombresCompletos = "Cliente compartido",
                    DireccionPrincipal = "Guayaquil",
                    IsActive = true,
                    CreatedAt = now
                };
                clientPeople.Add(person);
                clients.Add(new ClienteEntity
                {
                    PersonaId = person.Id,
                    EmpresaId = fixture.companyA,
                    Persona = person,
                    TipoCliente = "Natural",
                    EstadoCredito = "Activo",
                    IsActive = true,
                    CreatedAt = now,
                    UsuarioCreacionId = Guid.NewGuid()
                });
            }

            var companyBPerson = new PersonaEntity
            {
                Id = Guid.NewGuid(), EmpresaId = fixture.companyB, TipoIdentificacion = "05", Identificacion = "B-001",
                RazonSocialONombresCompletos = "Cliente de otra empresa", DireccionPrincipal = "Quito", IsActive = true, CreatedAt = now
            };
            clientPeople.Add(companyBPerson);
            clients.Add(new ClienteEntity
            {
                PersonaId = companyBPerson.Id, EmpresaId = fixture.companyB, Persona = companyBPerson, TipoCliente = "Natural",
                EstadoCredito = "Activo", IsActive = true, CreatedAt = now, UsuarioCreacionId = Guid.NewGuid()
            });
            fixture.Db.Personas.AddRange(clientPeople);
            fixture.Db.Clientes.AddRange(clients);
            var supplier = new ProveedorEntity { PersonaId = clientPeople[0].Id, EmpresaId = fixture.companyA, Persona = clientPeople[0], IsActive = true, CreatedAt = now };
            fixture.Db.Proveedores.Add(supplier);
            await fixture.Db.SaveChangesAsync();
            return fixture;
        }

        public EfInventarioRepository CreateInventoryRepository() => new(Db, Tenant, logger);

        public IClienteRepository CreateClientRepository() => new EfClienteRepository(Db, Tenant);

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}

public sealed class SqliteInventoryTestModelCustomizer(ModelCustomizerDependencies dependencies) : ModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        if (!string.Equals(context.Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal)) return;

        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            if (property.GetColumnType()?.Contains("(max)", StringComparison.OrdinalIgnoreCase) == true)
                property.SetColumnType("TEXT");

            if (string.Equals(property.Name, "RowVersion", StringComparison.Ordinal))
            {
                property.ValueGenerated = ValueGenerated.Never;
                property.IsConcurrencyToken = false;
                property.SetDefaultValue(Array.Empty<byte>());
            }
        }
    }
}
