using TestDeIa.Shared.Requests.Integraciones;

namespace TestDeIa.Application.Modules.Integraciones.Ports.In;

public interface IWhatsAppService
{
    Task<string> ProbarConfiguracionAsync(Guid empresaId, CancellationToken cancellationToken = default);

    Task<WhatsAppEnvioResponseDto> EnviarComprobanteWhatsAppAsync(
        EnviarWhatsAppDto dto,
        Guid empresaId,
        CancellationToken cancellationToken = default);

    Task<WhatsAppEnvioResponseDto> EnviarRecordatorioPagoAsync(
        EnviarRecordatorioPagoDto dto,
        Guid empresaId,
        CancellationToken cancellationToken = default);
}
