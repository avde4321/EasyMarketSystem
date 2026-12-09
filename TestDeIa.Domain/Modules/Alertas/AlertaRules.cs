namespace TestDeIa.Domain.Modules.Alertas;

public static class AlertaRules
{
    public static AlertaSeverity Certificado(DateTimeOffset vence, DateTimeOffset ahora, int diasAviso)
    {
        var dias = (vence.Date - ahora.Date).TotalDays;
        if (dias < 0) return AlertaSeverity.Critica;
        if (dias <= Math.Min(7, Math.Max(1, diasAviso))) return AlertaSeverity.Critica;
        if (dias <= Math.Max(1, diasAviso)) return AlertaSeverity.Advertencia;
        return AlertaSeverity.Informativa;
    }

    public static AlertaSeverity Vencimiento(DateTimeOffset fechaLimite, DateTimeOffset ahora) =>
        fechaLimite <= ahora ? AlertaSeverity.Critica : AlertaSeverity.Advertencia;
}
