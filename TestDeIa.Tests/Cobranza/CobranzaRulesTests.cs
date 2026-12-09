using TestDeIa.Domain.Modules.Cobranza;

namespace TestDeIa.Tests.Cobranza;

public sealed class CobranzaRulesTests
{
    [Fact]
    public void EligePreVencimientoSoloEnElUmbralConfigurado()
    {
        var due = new DateOnly(2026, 12, 20);
        Assert.Equal(CobranzaEtapa.PreVencimiento, CobranzaRules.ObtenerEtapa(due, due.AddDays(-3), 3, 7));
        Assert.Null(CobranzaRules.ObtenerEtapa(due, due.AddDays(-2), 3, 7));
    }

    [Fact]
    public void EligeVencimientoYMoraConFrecuencia()
    {
        var due = new DateOnly(2026, 12, 20);
        Assert.Equal(CobranzaEtapa.Vencimiento, CobranzaRules.ObtenerEtapa(due, due, 3, 7));
        Assert.Equal(CobranzaEtapa.Mora, CobranzaRules.ObtenerEtapa(due, due.AddDays(7), 3, 7));
        Assert.Null(CobranzaRules.ObtenerEtapa(due, due.AddDays(6), 3, 7));
    }

    [Fact]
    public void RechazaTokensVencidosYDeOtraEmpresaOCliente()
    {
        var company = Guid.NewGuid();
        var client = Guid.NewGuid();
        var otherCompany = Guid.NewGuid();
        var otherClient = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        Assert.True(CobranzaRules.TokenValido(company, client, company, client, now.AddMinutes(1), now));
        Assert.False(CobranzaRules.TokenValido(company, client, otherCompany, client, now.AddMinutes(1), now));
        Assert.False(CobranzaRules.TokenValido(company, client, company, otherClient, now.AddMinutes(1), now));
        Assert.False(CobranzaRules.TokenValido(company, client, company, client, now, now));
        Assert.False(CobranzaRules.TokenValido(Guid.Empty, client, company, client, now.AddMinutes(1), now));
    }
}
