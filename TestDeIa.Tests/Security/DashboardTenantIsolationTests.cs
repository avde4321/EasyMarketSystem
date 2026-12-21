using Microsoft.EntityFrameworkCore;
using TestDeIa.Domain.Modules.Caja.Entities;
using TestDeIa.Infrastructure.Adapters.Out.Dashboard;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Security;

public sealed class DashboardTenantIsolationTests
{
    [Fact]
    public async Task OperationalSignalsOnlyContainActiveCompanyData()
    {
        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = companyA };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var now = DateTimeOffset.UtcNow;
        foreach (var company in new[] { companyA, companyB })
        {
            var product = new ProductoEntity { Id = Guid.NewGuid(), EmpresaId = company, Nombre = company.ToString(), IsActive = true, ControlaStock = true };
            var warehouse = new BodegaEntity { Id = Guid.NewGuid(), EmpresaId = company, Nombre = "Principal", IsActive = true };
            db.Productos.Add(product);
            db.Bodegas.Add(warehouse);
            db.ProductosBodega.Add(new ProductoBodegaEntity { EmpresaId = company, ProductoId = product.Id, BodegaId = warehouse.Id, StockActual = 1, StockMinimo = 5, RowVersion = [1] });
            db.CajaMovimientos.Add(new CajaMovimientoEntity { Id = Guid.NewGuid(), EmpresaId = company, TipoMovimiento = TipoMovimientoCaja.IngresoManual, Monto = company == companyA ? 10 : 1000, FechaMovimiento = now });
        }
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        var repo = new EfDashboardAnalyticsRepository(db);
        var result = await repo.GetOperationalSignalsAsync(companyA, now.AddDays(-1), now.AddDays(1));
        Assert.Equal(10m, result.IngresosManualesCaja);
        Assert.Equal(1, result.AlertasStockTotal);
        Assert.Equal(companyA.ToString(), Assert.Single(result.StockMinimo).Producto);
        var other = await repo.GetOperationalSignalsAsync(companyB, now.AddDays(-1), now.AddDays(1));
        Assert.Equal(0m, other.IngresosManualesCaja);
        Assert.Empty(other.StockMinimo);
    }
}
