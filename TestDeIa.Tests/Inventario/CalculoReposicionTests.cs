using TestDeIa.Domain.Modules.Inventario;

namespace TestDeIa.Tests.Inventario;

public sealed class CalculoReposicionTests
{
    [Fact]
    public void CalculatesDailyVelocityCoverageAndLeadTimeQuantityTransparently()
    {
        var result = CalculoReposicion.Calcular(unidadesVendidas: 60m, diasAnalizados: 30, stockActual: 10m,
            stockMinimo: 5m, stockObjetivo: 25m, diasEntrega: 8);

        Assert.Equal(2m, result.PromedioDiario);
        Assert.Equal(5m, result.DiasCobertura);
        Assert.Equal(15m, result.CantidadSugerida);
    }

    [Fact]
    public void NoSuggestsReplenishmentWhenStockAlreadyMeetsCalculatedTarget()
    {
        var result = CalculoReposicion.Calcular(30m, 30, 50m, 5m, 20m, 4);
        Assert.Equal(0m, result.CantidadSugerida);
    }

    [Fact]
    public void NoSalesAreReportedAsUnboundedCoverageWithoutDividingByZero()
    {
        var result = CalculoReposicion.Calcular(0m, 30, 12m, 2m, 8m, 3);
        Assert.Equal(decimal.MaxValue, result.DiasCobertura);
    }
}
