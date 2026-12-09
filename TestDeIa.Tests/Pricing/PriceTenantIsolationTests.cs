using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Pricing;

public sealed class PriceTenantIsolationTests
{
    [Fact]
    public async Task PriceListsAndWalletAccountsAreScopedToActiveCompany()
    {
        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = companyA };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase($"pricing-{Guid.NewGuid():N}").Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        await db.Database.EnsureCreatedAsync();
        db.ListasPrecio.AddRange(
            new ListaPrecioEntity { EmpresaId = companyA, Nombre = "A", VigenteDesde = DateOnly.FromDateTime(DateTime.Today) },
            new ListaPrecioEntity { EmpresaId = companyB, Nombre = "B", VigenteDesde = DateOnly.FromDateTime(DateTime.Today) });
        db.SaldoFavorCuentas.AddRange(
            new SaldoFavorCuentaEntity { EmpresaId = companyA, ClienteId = Guid.NewGuid(), SaldoActual = 5m },
            new SaldoFavorCuentaEntity { EmpresaId = companyB, ClienteId = Guid.NewGuid(), SaldoActual = 50m });
        await db.SaveChangesAsync();

        Assert.Equal(new[] { "A" }, await db.ListasPrecio.Select(x => x.Nombre).ToArrayAsync());
        Assert.Single(await db.SaldoFavorCuentas.ToListAsync());
        Assert.Equal(1, await db.ListasPrecio.IgnoreQueryFilters().CountAsync(x => x.EmpresaId == companyB));
    }
}
