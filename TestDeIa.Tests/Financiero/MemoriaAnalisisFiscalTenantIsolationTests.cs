using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Adapters.Out.Financiero;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Financiero;

public sealed class MemoriaAnalisisFiscalTenantIsolationTests
{
    [Fact]
    public async Task HistoricalAnalysisMemoriesRemainCompanyScopedEvenInSystemContext()
    {
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"fiscal-memory-tenant-{Guid.NewGuid():N}")
            .Options;
        var empresaA = Guid.NewGuid();
        var empresaB = Guid.NewGuid();

        await using (var seed = new TestDeIaDbContext(options, new TenantContextAccessor { IsSystemContext = true }))
        {
            seed.MemoriasAnalisisFiscal.AddRange(
                CreateMemory(empresaA, 5, 2026),
                CreateMemory(empresaB, 5, 2026));
            await seed.SaveChangesAsync();
        }

        var tenantContext = new TenantContextAccessor
        {
            EmpresaId = empresaA,
            IsSystemContext = true
        };
        await using var tenantDb = new TestDeIaDbContext(options, tenantContext);
        var repository = new EfFinancieroReportesRepository(tenantDb, tenantContext);

        var memories = await repository.ObtenerMemoriasHistoricasAsync(6, 2026, 3);

        var memory = Assert.Single(memories);
        Assert.Equal(empresaA, memory.EmpresaId);
    }

    private static MemoriaAnalisisFiscalEntity CreateMemory(Guid empresaId, int month, int year)
    {
        return new MemoriaAnalisisFiscalEntity
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            Mes = month,
            Anio = year,
            ResumenNumericoJson = "{}",
            RazonamientoIA = "",
            ContextoPrevioUtilizado = "",
            CreatedAt = new DateTimeOffset(year, month, 1, 0, 0, 0, TimeSpan.Zero)
        };
    }
}
