namespace TestDeIa.Shared.Responses.Integraciones;

public sealed class WhatsAppConfiguracionPruebaResponse
{
    public string Message { get; set; } = string.Empty;
    public string PhoneNumberId { get; set; } = string.Empty;
    public string? DisplayPhoneNumber { get; set; }
    public string? VerifiedName { get; set; }
}
