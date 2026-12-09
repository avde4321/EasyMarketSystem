using TestDeIa.Shared.Responses.Alertas;

namespace TestDeIa.Application.Modules.Alertas.Ports.In;

public interface IEmpresaAlertasService
{
    Task EvaluarAsync(Guid empresaId, CancellationToken cancellationToken);
    Task<AlertaResumenResponse> ObtenerResumenAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AlertaResponse>> ListarAsync(bool incluirRevisadas, CancellationToken cancellationToken);
    Task<bool> MarcarRevisadaAsync(Guid alertaId, CancellationToken cancellationToken);
    Task<AlertaConfiguracionResponse> ObtenerConfiguracionAsync(CancellationToken cancellationToken);
    Task ActualizarConfiguracionAsync(AlertaConfiguracionResponse config, CancellationToken cancellationToken);
}
