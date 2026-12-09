using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Cobranza;

public sealed class CobranzaPersistenceTests
{
    [Fact]
    public async Task BitacoraEstaAisladaPorEmpresaYClaveDeIdempotenciaEsUnica()
    {
        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = companyA };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"cobranza-tenant-{Guid.NewGuid():N}").Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        db.CobranzaGestiones.AddRange(
            new CobranzaGestionEntity { EmpresaId = companyA, ClienteId = Guid.NewGuid(), FacturaId = Guid.NewGuid(), TipoGestion = "RecordatorioAutomatico", ClaveIdempotencia = "COBRANZA:A:20261209" },
            new CobranzaGestionEntity { EmpresaId = companyB, ClienteId = Guid.NewGuid(), FacturaId = Guid.NewGuid(), TipoGestion = "RecordatorioAutomatico", ClaveIdempotencia = "COBRANZA:B:20261209" });
        await db.SaveChangesAsync();

        var visible = await db.CobranzaGestiones.AsNoTracking().ToListAsync();
        Assert.Single(visible);
        Assert.Equal(companyA, visible[0].EmpresaId);

        var idempotencyIndex = db.Model.FindEntityType(typeof(CobranzaGestionEntity))!.GetIndexes()
            .Single(index => index.Properties.Select(property => property.Name).SequenceEqual([nameof(CobranzaGestionEntity.EmpresaId), nameof(CobranzaGestionEntity.ClaveIdempotencia)]));
        Assert.True(idempotencyIndex.IsUnique);
    }
}
