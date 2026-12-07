using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Integraciones;

public sealed class WhatsAppConfiguracionRequest
{
    [StringLength(600)]
    public string? AccessToken { get; set; }

    [Required, StringLength(80)]
    public string PhoneNumberId { get; set; } = string.Empty;

    [StringLength(80)]
    public string? BusinessAccountId { get; set; }

    [Required, StringLength(100)]
    public string ComprobanteTemplateName { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string RecordatorioPagoTemplateName { get; set; } = string.Empty;

    public bool Habilitado { get; set; }

    public bool EnviarComprobantesAutomaticamente { get; set; } = true;

    public bool PermitirRecordatoriosCobro { get; set; } = true;
}
