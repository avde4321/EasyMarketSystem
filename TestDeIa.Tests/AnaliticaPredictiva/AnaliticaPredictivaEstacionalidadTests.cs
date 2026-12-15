using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.AnaliticaPredictiva.Models;
using TestDeIa.Application.Modules.AnaliticaPredictiva.Ports.Out;
using TestDeIa.Application.Modules.AnaliticaPredictiva.UseCases;

namespace TestDeIa.Tests.AnaliticaPredictiva;

public sealed class AnaliticaPredictivaEstacionalidadTests
{
    [Fact]
    public async Task FlagsRecurringHighDecemberOnlyWhenTwoYearsSupportThePattern()
    {
        var empresaId = Guid.NewGuid();
        var periodos = Enumerable.Range(0, 24).Select(offset =>
        {
            var date = new DateTime(2024, 12, 1).AddMonths(offset);
            var sales = date.Month == 12 ? 150m : 100m;
            return new PeriodoAnaliticoMensual(date.Year, date.Month, sales, 0m, sales, 0m);
        }).ToArray();
        var repository = new FakeRepository(periodos);
        var tenant = new TestTenantContext { EmpresaId = empresaId };
        var useCase = new AnaliticaPredictivaUseCase(repository, tenant);

        var result = await useCase.ObtenerAnalisisAsync(null, 24, 20);

        var december = Assert.Single(result.PatronesEstacionales, item => item.Mes == 12);
        Assert.Equal("Alta recurrente", december.Temporada);
        Assert.Equal("Navidad y fin de año", december.EventoCalendario);
        Assert.Equal(2, december.AniosObservados);
        Assert.Equal("Flujo alto", result.EvolucionMensual.Single(item => item.Anio == 2024 && item.Mes == 12).NivelActividad);
    }

    private sealed class FakeRepository(IReadOnlyCollection<PeriodoAnaliticoMensual> periods) : IAnaliticaPredictivaRepository
    {
        public Task<(IReadOnlyCollection<ProductoAnaliticaFuente> Productos, ResumenPeriodoAnalitico Actual, ResumenPeriodoAnalitico Anterior, IReadOnlyCollection<PeriodoAnaliticoMensual> PeriodosMensuales)> ObtenerDatosAsync(
            Guid empresaId,
            Guid? bodegaId,
            int mesesHistoricos,
            int anioFinExclusivo,
            int mesFinExclusivo,
            CancellationToken cancellationToken = default) => Task.FromResult<(
                IReadOnlyCollection<ProductoAnaliticaFuente>,
                ResumenPeriodoAnalitico,
                ResumenPeriodoAnalitico,
                IReadOnlyCollection<PeriodoAnaliticoMensual>)>(([], new(0, 0, 0, 0), new(0, 0, 0, 0), periods));
    }

    private sealed class TestTenantContext : ITenantContextAccessor
    {
        public Guid? EmpresaId { get; set; }
        public Guid? UserId { get; set; }
        public bool IsSystemContext { get; set; }
        public bool IsPlatformOwner { get; set; }
        public bool IsApiKeyContext { get; set; }
    }
}
