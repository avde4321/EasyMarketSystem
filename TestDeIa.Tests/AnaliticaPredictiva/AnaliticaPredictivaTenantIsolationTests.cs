using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Modules.AnaliticaPredictiva.UseCases;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Adapters.Out.AnaliticaPredictiva;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.AnaliticaPredictiva;

public sealed class AnaliticaPredictivaTenantIsolationTests
{
    [Fact]
    public async Task AnalysisIncludesOnlyTheSelectedCompanyEvenWhenGlobalFiltersAreBypassed()
    {
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"predictive-tenant-{Guid.NewGuid():N}")
            .Options;
        var empresaA = Guid.NewGuid();
        var empresaB = Guid.NewGuid();
        var (productA, warehouseA) = AddCompanyData(options, empresaA, 4m, 40m);
        AddCompanyData(options, empresaB, 900m, 9000m);

        var tenantContext = new TenantContextAccessor { EmpresaId = empresaA, IsSystemContext = true };
        await using var db = new TestDeIaDbContext(options, tenantContext);
        var repository = new EfAnaliticaPredictivaRepository(db);

        var result = await repository.ObtenerDatosAsync(empresaA, null, 6, 2026, 12);

        var product = Assert.Single(result.Productos);
        Assert.Equal(productA, product.ProductoId);
        Assert.Equal(warehouseA, product.BodegaId);
        Assert.Equal(4m, product.Historico.Single().UnidadesVendidas);
        Assert.Equal(40m, result.Actual.Ventas);
        Assert.Equal(6, result.PeriodosMensuales.Count);
        Assert.Contains(result.PeriodosMensuales, item => item.Mes == 11 && item.Ventas == 40m);
        Assert.Equal(0m, result.PeriodosMensuales.Single(item => item.Mes == 6).Ventas);
    }

    [Fact]
    public async Task SalesOfNonStockServiceAppearInAnalyticsWithoutInventoryForecastStock()
    {
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"predictive-service-{Guid.NewGuid():N}")
            .Options;
        var empresaId = Guid.NewGuid();
        var (_, bodegaId) = AddCompanyData(options, empresaId, 1m, 10m);
        var servicioId = Guid.NewGuid();
        var facturaId = Guid.NewGuid();
        await using (var seed = new TestDeIaDbContext(options, new TenantContextAccessor { IsSystemContext = true }))
        {
            seed.Productos.Add(new ProductoEntity
            {
                Id = servicioId,
                EmpresaId = empresaId,
                Codigo = "SERV-01",
                Nombre = "Asesoría profesional",
                NaturalezaItem = "Servicio",
                ControlaStock = false,
                IsActive = true
            });
            seed.Facturas.Add(new FacturaEntity
            {
                Id = facturaId,
                EmpresaId = empresaId,
                Estado = FacturaEstado.AUTORIZADO,
                BodegaId = bodegaId,
                FechaEmision = new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero)
            });
            seed.FacturaDetalles.Add(new FacturaDetalleEntity
            {
                Id = Guid.NewGuid(),
                FacturaId = facturaId,
                ProductoId = servicioId,
                CodigoProducto = "SERV-01",
                NombreProducto = "Asesoría profesional",
                Cantidad = 2m,
                PrecioUnitario = 150m,
                Total = 300m,
                Subtotal = 300m
            });
            await seed.SaveChangesAsync();
        }

        var tenant = new TenantContextAccessor { EmpresaId = empresaId, IsSystemContext = true };
        await using var db = new TestDeIaDbContext(options, tenant);
        var repository = new EfAnaliticaPredictivaRepository(db);
        var result = await repository.ObtenerDatosAsync(empresaId, null, 6, 2026, 12);

        var service = Assert.Single(result.Productos, item => item.ProductoId == servicioId);
        Assert.Equal("Servicio", service.NaturalezaItem);
        Assert.False(service.ControlaStock);
        Assert.Equal(Guid.Empty, service.BodegaId);
        Assert.Equal(2m, Assert.Single(service.Historico).UnidadesVendidas);
        Assert.Equal(310m, result.PeriodosMensuales.Single(item => item.Mes == 11).Ventas);
        Assert.Equal(10m, result.PeriodosMensuales.Single(item => item.Mes == 11).VentasProductos);
        Assert.Equal(300m, result.PeriodosMensuales.Single(item => item.Mes == 11).VentasServicios);

        var report = await new AnaliticaPredictivaUseCase(repository, tenant).ObtenerAnalisisAsync(null, 6, 20);
        var topService = Assert.Single(report.ServiciosMasVendidos, item => item.ProductoId == servicioId);
        Assert.Equal(300m, topService.ImporteVentasUltimosTresMeses);
        Assert.DoesNotContain(report.ReposicionSugerida, item => item.ProductoId == servicioId);
    }

    private static (Guid ProductId, Guid WarehouseId) AddCompanyData(
        DbContextOptions<TestDeIaDbContext> options,
        Guid empresaId,
        decimal quantity,
        decimal total)
    {
        var productId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        using var db = new TestDeIaDbContext(options, new TenantContextAccessor { IsSystemContext = true });
        db.Productos.Add(new ProductoEntity
        {
            Id = productId,
            EmpresaId = empresaId,
            Codigo = $"P-{productId:N}"[..10],
            Nombre = "Producto de prueba",
            ControlaStock = true,
            IsActive = true,
            CostoPromedio = 2m
        });
        db.Bodegas.Add(new BodegaEntity { Id = warehouseId, EmpresaId = empresaId, Nombre = "Bodega prueba", IsActive = true });
        db.ProductosBodega.Add(new ProductoBodegaEntity
        {
            ProductoId = productId,
            BodegaId = warehouseId,
            EmpresaId = empresaId,
            EsActivo = true,
            StockActual = 10m,
            StockMinimo = 2m,
            StockObjetivo = 12m,
            DiasEntregaProveedor = 4,
            RowVersion = [1]
        });
        db.Facturas.Add(new FacturaEntity
        {
            Id = invoiceId,
            EmpresaId = empresaId,
            Estado = FacturaEstado.AUTORIZADO,
            BodegaId = warehouseId,
            FechaEmision = new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero)
        });
        db.FacturaDetalles.Add(new FacturaDetalleEntity
        {
            Id = Guid.NewGuid(),
            FacturaId = invoiceId,
            ProductoId = productId,
            Cantidad = quantity,
            Total = total,
            Subtotal = total
        });
        db.SaveChanges();
        return (productId, warehouseId);
    }
}
