using Microsoft.EntityFrameworkCore;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Domain.Modules.Inventario;
using TestDeIa.Infrastructure.Adapters.Out.Dashboard;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Dashboard;

public sealed class DashboardConsumptionTests
{
    [Fact]
    public async Task ConsumptionKeepsLegacyMovementsAndIsolatesCompanies()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = a };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var now = DateTimeOffset.UtcNow;
        foreach (var company in new[] { a, b })
        {
            var product = new ProductoEntity { Id = Guid.NewGuid(), EmpresaId = company, Nombre = company.ToString(), IsActive = true, ControlaStock = true };
            var warehouse = new BodegaEntity { Id = Guid.NewGuid(), EmpresaId = company, Nombre = "Principal", IsActive = true };
            var invoice = new FacturaEntity { Id = Guid.NewGuid(), EmpresaId = company, FechaEmision = now, Estado = FacturaEstado.AUTORIZADO };
            invoice.Detalles.Add(new FacturaDetalleEntity { Id = Guid.NewGuid(), FacturaId = invoice.Id, ProductoId = product.Id, Cantidad = 5 });
            db.Productos.Add(product);
            db.Bodegas.Add(warehouse);
            db.Facturas.Add(invoice);
            db.ProductosBodega.Add(new ProductoBodegaEntity { EmpresaId = company, ProductoId = product.Id, BodegaId = warehouse.Id, StockActual = 20, RowVersion = [1] });
            db.KardexMovimientos.Add(new KardexMovimientoEntity { Id = Guid.NewGuid(), EmpresaId = company, ProductoId = product.Id,
                BodegaId = warehouse.Id, FechaMovimiento = now, TipoMovimiento = TipoMovimientoInventario.SalidaVenta,
                Concepto = "Factura histórica", CantidadSalida = company == a ? 3 : 100 });
            db.KardexMovimientos.Add(new KardexMovimientoEntity { Id = Guid.NewGuid(), EmpresaId = company, ProductoId = product.Id,
                BodegaId = warehouse.Id, FechaMovimiento = now, TipoMovimiento = TipoMovimientoInventario.SalidaVenta,
                Concepto = "Otro movimiento", CantidadSalida = 50 });
        }
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        var repo = new EfDashboardAnalyticsRepository(db);
        var result = Assert.Single(await repo.GetConsumoHistoricoAsync(now.AddDays(-1), now.AddDays(1), 15));
        Assert.Equal(a.ToString(), result.NombreProducto);
        Assert.Equal(3m, Assert.Single(result.ConsumosDiarios).Cantidad);
    }
}
