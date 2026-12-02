namespace TestDeIa.Shared.Responses.Integraciones;

public sealed class WhatsAppConfiguracionResponse
{
    public Guid EmpresaId { get; set; }
    public string PhoneNumberId { get; set; } = string.Empty;
    public string? BusinessAccountId { get; set; }
    public string ComprobanteTemplateName { get; set; } = string.Empty;
    public string RecordatorioPagoTemplateName { get; set; } = string.Empty;
    public bool Habilitado { get; set; }
    public bool TokenConfigurado { get; set; }
    public DateTimeOffset? Actualizado { get; set; }
}
