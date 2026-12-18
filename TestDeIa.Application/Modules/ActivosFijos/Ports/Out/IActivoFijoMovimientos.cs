using TestDeIa.Shared.Requests.ActivosFijos;
using TestDeIa.Shared.Responses.ActivosFijos;

namespace TestDeIa.Application.Modules.ActivosFijos.Ports.Out;

public interface IActivoFijoMovimientos
{
    Task<MovimientoActivoFijoResponse?> DepreciarAsync(Guid empresaId, Guid id, Guid usuarioId, DepreciarActivoFijoRequest request, CancellationToken ct);
    Task<MovimientoActivoFijoResponse?> DarBajaAsync(Guid empresaId, Guid id, Guid usuarioId, DarBajaActivoFijoRequest request, CancellationToken ct);
}
