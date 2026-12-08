using TestDeIa.Shared.Requests.Integraciones;
using TestDeIa.Shared.Responses.Integraciones;

namespace TestDeIa.Application.Modules.Integraciones.Ports.In;

public interface IWhatsAppConfiguracionService
{
    Task<WhatsAppConfiguracionResponse?> ObtenerAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<WhatsAppConfiguracionResponse>> ObtenerAsignadasAsync(CancellationToken cancellationToken = default);
    Task<WhatsAppConfiguracionResponse> GuardarAsync(WhatsAppConfiguracionRequest request, CancellationToken cancellationToken = default);
}
