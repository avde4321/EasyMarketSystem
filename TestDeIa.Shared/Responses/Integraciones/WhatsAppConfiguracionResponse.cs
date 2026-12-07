namespace TestDeIa.Shared.Responses.Integraciones;

public sealed class WhatsAppConfiguracionResponse
{
    public Guid EmpresaId { get; set; }
    public string EmpresaNombre { get; set; } = string.Empty;
    public string EmpresaRuc { get; set; } = string.Empty;
    public string PhoneNumberId { get; set; } = string.Empty;
    public string? DisplayPhoneNumber { get; set; }
    public string? BusinessAccountId { get; set; }
    public string ComprobanteTemplateName { get; set; } = string.Empty;
    public string RecordatorioPagoTemplateName { get; set; } = string.Empty;
    public bool Habilitado { get; set; }
    public bool EnviarComprobantesAutomaticamente { get; set; }
    public bool PermitirRecordatoriosCobro { get; set; }
    public bool TokenConfigurado { get; set; }
    public bool ConfiguracionRegistrada { get; set; }
    public DateTimeOffset? Actualizado { get; set; }
}
