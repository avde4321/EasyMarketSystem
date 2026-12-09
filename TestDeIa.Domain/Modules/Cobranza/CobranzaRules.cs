namespace TestDeIa.Domain.Modules.Cobranza;

public static class CobranzaRules
{
    public static CobranzaEtapa? ObtenerEtapa(DateOnly vencimiento, DateOnly hoy, int diasAvisoPrevio, int frecuenciaMoraDias)
    {
        if (vencimiento == hoy) return CobranzaEtapa.Vencimiento;
        if (vencimiento > hoy && vencimiento.DayNumber - hoy.DayNumber == Math.Clamp(diasAvisoPrevio, 1, 30))
            return CobranzaEtapa.PreVencimiento;
        if (vencimiento < hoy && (hoy.DayNumber - vencimiento.DayNumber) % Math.Clamp(frecuenciaMoraDias, 1, 90) == 0)
            return CobranzaEtapa.Mora;
        return null;
    }

    public static bool TokenValido(Guid empresaId, Guid clienteId, DateTimeOffset expira, DateTimeOffset ahora) =>
        empresaId != Guid.Empty && clienteId != Guid.Empty && expira > ahora;

    public static bool TokenValido(Guid tokenEmpresaId, Guid tokenClienteId, Guid registroEmpresaId, Guid registroClienteId,
        DateTimeOffset expira, DateTimeOffset ahora) =>
        TokenValido(tokenEmpresaId, tokenClienteId, expira, ahora) &&
        tokenEmpresaId == registroEmpresaId && tokenClienteId == registroClienteId;
}
