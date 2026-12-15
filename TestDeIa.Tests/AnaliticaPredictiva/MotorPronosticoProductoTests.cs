using TestDeIa.Domain.Modules.AnaliticaPredictiva;

namespace TestDeIa.Tests.AnaliticaPredictiva;

public sealed class MotorPronosticoProductoTests
{
    [Fact]
    public void ForecastUsesRecentHistoryAndBoundsTrendAdjustment()
    {
        var history = new[]
        {
            new ProductoPeriodoMetricas(2026, 11, 120m, 1200m, 10m, 500m),
            new ProductoPeriodoMetricas(2026, 10, 100m, 1000m, 10m, 500m),
            new ProductoPeriodoMetricas(2026, 9, 80m, 800m, 8m, 400m),
            new ProductoPeriodoMetricas(2026, 8, 20m, 200m, 2m, 100m),
            new ProductoPeriodoMetricas(2026, 7, 20m, 200m, 2m, 100m),
            new ProductoPeriodoMetricas(2026, 6, 20m, 200m, 2m, 100m)
        };

        var result = MotorPronosticoProducto.Calcular(history, 2026, 12, 30m, 20m, 50m, 5);

        Assert.Equal("Crecimiento", result.Tendencia);
        Assert.InRange(result.VariacionVentasPorcentual, 5m, 1000m);
        Assert.True(result.ProyeccionUnidades30Dias > 0m);
        Assert.Equal(result.ProyeccionUnidades30Dias * 2m, result.ProyeccionUnidades60Dias);
        Assert.Equal(result.ProyeccionUnidades30Dias * 3m, result.ProyeccionUnidades90Dias);
        Assert.True(result.CantidadSugerida >= 0m);
        Assert.Equal("Media", result.Confianza);
    }

    [Fact]
    public void ForecastDoesNotSuggestNegativePurchaseAndFlagsUnsoldStock()
    {
        var result = MotorPronosticoProducto.Calcular([], 2026, 12, 20m, 0m, 0m, 0);

        Assert.Equal(0m, result.CantidadSugerida);
        Assert.Equal(decimal.MaxValue, result.DiasCobertura);
        Assert.Contains("Sin ventas", result.Recomendacion, StringComparison.Ordinal);
        Assert.Equal("Baja", result.Confianza);
    }
}
