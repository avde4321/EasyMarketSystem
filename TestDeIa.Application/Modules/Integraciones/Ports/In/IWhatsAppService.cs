using TestDeIa.Shared.Requests.Integraciones;
using TestDeIa.Shared.Responses.Integraciones;

namespace TestDeIa.Application.Modules.Integraciones.Ports.In;

public interface IWhatsAppService
{
    Task<WhatsAppConfiguracionPruebaResponse> ProbarConfiguracionAsync(Guid empresaId, CancellationToken cancellationToken = default);

    Task<WhatsAppEnvioResponseDto> EnviarComprobanteWhatsAppAsync(
        EnviarWhatsAppDto dto,
        Guid empresaId,
        CancellationToken cancellationToken = default);

    Task<WhatsAppEnvioResponseDto> EnviarRecordatorioPagoAsync(
        EnviarRecordatorioPagoDto dto,
        Guid empresaId,
        CancellationToken cancellationToken = default);
}
