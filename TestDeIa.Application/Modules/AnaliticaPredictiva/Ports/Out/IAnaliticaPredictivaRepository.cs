using TestDeIa.Application.Modules.AnaliticaPredictiva.Models;

namespace TestDeIa.Application.Modules.AnaliticaPredictiva.Ports.Out;

public interface IAnaliticaPredictivaRepository
{
    Task<(IReadOnlyCollection<ProductoAnaliticaFuente> Productos, ResumenPeriodoAnalitico Actual, ResumenPeriodoAnalitico Anterior, IReadOnlyCollection<PeriodoAnaliticoMensual> PeriodosMensuales)> ObtenerDatosAsync(
        Guid empresaId,
        Guid? bodegaId,
        int mesesHistoricos,
        int anioFinExclusivo,
        int mesFinExclusivo,
        CancellationToken cancellationToken = default);
}
