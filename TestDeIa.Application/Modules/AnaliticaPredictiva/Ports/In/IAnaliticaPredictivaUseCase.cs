using TestDeIa.Shared.Responses.AnaliticaPredictiva;

namespace TestDeIa.Application.Modules.AnaliticaPredictiva.Ports.In;

public interface IAnaliticaPredictivaUseCase
{
    Task<AnalisisPredictivoResponse> ObtenerAnalisisAsync(
        Guid? bodegaId,
        int mesesHistoricos,
        int limiteProductos,
        CancellationToken cancellationToken = default);
}
