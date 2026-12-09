using TestDeIa.Application.Modules.Cobranza.Models;
using TestDeIa.Shared.Requests.Cobranza;
using TestDeIa.Shared.Responses.Cobranza;

namespace TestDeIa.Application.Modules.Cobranza.Ports.In;

public interface ICobranzaService
{
    Task<CobranzaConfiguracionResponse> ObtenerConfiguracionAsync(CancellationToken cancellationToken);
    Task GuardarConfiguracionAsync(GuardarCobranzaConfiguracionRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<CobranzaFacturaResponse>> ObtenerCarteraAsync(string? termino, CancellationToken cancellationToken);
    Task<IReadOnlyList<CobranzaGestionResponse>> ObtenerGestionesAsync(Guid? facturaId, CancellationToken cancellationToken);
    Task RegistrarPromesaAsync(RegistrarPromesaPagoRequest request, Guid? usuarioId, CancellationToken cancellationToken);
    Task<CobranzaPortalLinkResponse> CrearEnlacePortalAsync(Guid clienteId, Guid? usuarioId, CancellationToken cancellationToken);
    Task RevocarEnlacesPortalAsync(Guid clienteId, CancellationToken cancellationToken);
    Task<PortalClienteAccess?> ValidarTokenPublicoAsync(string token, CancellationToken cancellationToken);
    Task<CobranzaEstadoCuentaResponse?> ObtenerEstadoCuentaPublicoAsync(string token, CancellationToken cancellationToken);
    Task<bool> EnviarRecordatorioManualAsync(Guid facturaId, Guid? usuarioId, CancellationToken cancellationToken);
    Task EvaluarEmpresaAsync(Guid empresaId, CancellationToken cancellationToken);
}
