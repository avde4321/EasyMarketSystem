using TestDeIa.Application.Modules.Cobranza.Models;
using TestDeIa.Application.Modules.Cobranza.Ports.In;
using TestDeIa.Application.Modules.Integraciones.Ports.In;
using TestDeIa.Shared.Requests.Integraciones;

namespace TestDeIa.Api.Messaging;

public sealed class CobranzaAvisoSender(SmtpFacturaEmailSender emailSender, IWhatsAppService whatsAppService,
    ILogger<CobranzaAvisoSender> logger) : ICobranzaAvisoSender
{
    public async Task<CobranzaAvisoResultado> EnviarAsync(CobranzaAviso aviso, CancellationToken cancellationToken)
    {
        var outcomes = new List<(string Channel, bool Success, string Message)>();
        if (aviso.EnviarEmail && !string.IsNullOrWhiteSpace(aviso.Email))
        {
            try
            {
                await emailSender.SendCobranzaReminderAsync(aviso.EmpresaId, aviso.Email, aviso.NombreCliente,
                    aviso.NumeroComprobante, aviso.Saldo, aviso.PortalUrl, cancellationToken);
                outcomes.Add(("SMTP", true, "Correo enviado."));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("No se pudo enviar aviso de cobranza por SMTP. EmpresaId={EmpresaId}, FacturaId={FacturaId}, ErrorType={ErrorType}",
                    aviso.EmpresaId, aviso.FacturaId, exception.GetType().Name);
                outcomes.Add(("SMTP", false, Safe(exception.Message)));
            }
        }
        if (aviso.EnviarWhatsApp && !string.IsNullOrWhiteSpace(aviso.Telefono))
        {
            var response = await whatsAppService.EnviarRecordatorioPagoAsync(new EnviarRecordatorioPagoDto
            {
                NumeroTelefono = aviso.Telefono,
                NombreCliente = aviso.NombreCliente,
                SaldoPendiente = aviso.Saldo,
                LinkPago = aviso.PortalUrl,
                MensajePersonalizado = $"Recordatorio de cobro: etapa {aviso.Etapa}.",
                DocumentoId = aviso.FacturaId,
                IdempotencyKey = aviso.IdempotencyKey
            }, aviso.EmpresaId, cancellationToken);
            outcomes.Add(("WhatsApp", response.Succeeded, response.Mensaje ?? "Sin detalle de respuesta."));
        }
        if (outcomes.Count == 0)
            return new("Error", "Ninguno", "La empresa no habilitó un canal o el cliente no tiene un destino configurado.");
        var succeeded = outcomes.Count(x => x.Success);
        var state = succeeded == outcomes.Count ? "Enviado" : succeeded > 0 ? "Parcial" : "Error";
        return new(state, string.Join(", ", outcomes.Select(x => x.Channel)), string.Join(" ", outcomes.Select(x => $"{x.Channel}: {Safe(x.Message)}")));
    }

    private static string Safe(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Sin detalle técnico.";
        var sanitized = System.Text.RegularExpressions.Regex.Replace(value, "(?i)Bearer\\s+\\S+", "Bearer [REDACTED]");
        return sanitized.Length <= 1000 ? sanitized : sanitized[..997] + "...";
    }
}
