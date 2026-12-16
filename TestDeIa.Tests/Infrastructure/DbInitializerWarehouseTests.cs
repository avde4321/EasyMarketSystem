using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Infrastructure;

public sealed class DbInitializerWarehouseTests
{
    [Fact]
    public async Task ReusesWarehouseByTenantAndCodeEvenWhenRenamed()
    {
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var db = new TestDeIaDbContext(options, new TenantContextAccessor { IsSystemContext = true });
        var empresa = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var existingId = Guid.NewGuid();
        db.Bodegas.AddRange(
            new BodegaEntity { Id = existingId, EmpresaId = empresa, Codigo = "001", Nombre = "Matriz renombrada" },
            new BodegaEntity { Id = Guid.NewGuid(), EmpresaId = Guid.NewGuid(), Codigo = "001", Nombre = "Principal" });
        await db.SaveChangesAsync();

        // Only the context is used by this provisioning step.
        var initializer = new DbInitializer(db, null!, null!, null!, null!, null!, null!);
        await initializer.EnsureDefaultWarehouseAndPointAsync(CancellationToken.None);
        await db.SaveChangesAsync();
        await initializer.EnsureDefaultWarehouseAndPointAsync(CancellationToken.None);
        await db.SaveChangesAsync();

        Assert.Equal(1, await db.Bodegas.IgnoreQueryFilters().CountAsync(x => x.EmpresaId == empresa && x.Codigo == "001"));
        Assert.Equal(existingId, (await db.EmpresaPuntosEmision.IgnoreQueryFilters()
            .SingleAsync(x => x.EmpresaEmisoraId == empresa)).BodegaId);
    }
}
