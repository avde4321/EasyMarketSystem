using TestDeIa.Domain.Modules.Alertas;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace TestDeIa.Tests.Alertas;

public sealed class AlertaRulesTests
{
    [Fact]
    public void CertificadoVencidoEsCritico()
    {
        var now = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(AlertaSeverity.Critica, AlertaRules.Certificado(now.AddDays(-1), now, 30));
    }

    [Fact]
    public void CertificadoEnUmbralDeAvisoEsAdvertencia()
    {
        var now = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(AlertaSeverity.Advertencia, AlertaRules.Certificado(now.AddDays(20), now, 30));
    }

    [Fact]
    public void FechaLimiteAlcanzadaEsCritica()
    {
        var now = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(AlertaSeverity.Critica, AlertaRules.Vencimiento(now, now));
    }

    [Fact]
    public async Task FiltroGlobalDeAlertasAislaEmpresas()
    {
        var empresaA = Guid.NewGuid();
        var empresaB = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = empresaA };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"alertas-tenant-{Guid.NewGuid():N}").Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        db.EmpresaAlertas.AddRange(
            new EmpresaAlertaEntity { EmpresaId = empresaA, Clave = "stock:a", Titulo = "A", Detalle = "A", Modulo = "Inventario", Enlace = "inventario" },
            new EmpresaAlertaEntity { EmpresaId = empresaB, Clave = "stock:b", Titulo = "B", Detalle = "B", Modulo = "Inventario", Enlace = "inventario" });
        await db.SaveChangesAsync();

        var visible = await db.EmpresaAlertas.ToListAsync();
        Assert.Single(visible);
        Assert.Equal(empresaA, visible[0].EmpresaId);
    }
}
