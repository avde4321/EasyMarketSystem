namespace TestDeIa.Domain.Modules.AnaliticaPredictiva;

public sealed record ProductoPeriodoMetricas(
    int Anio,
    int Mes,
    decimal UnidadesVendidas,
    decimal ImporteVentas,
    decimal UnidadesCompradas,
    decimal ImporteCompras);

public sealed record ResultadoPronosticoProducto(
    decimal UnidadesVendidasUltimosTresMeses,
    decimal ImporteVentasUltimosTresMeses,
    decimal UnidadesCompradasUltimosTresMeses,
    decimal ImporteComprasUltimosTresMeses,
    decimal VariacionVentasPorcentual,
    decimal ProyeccionUnidades30Dias,
    decimal ProyeccionUnidades60Dias,
    decimal ProyeccionUnidades90Dias,
    decimal PromedioDiarioPronosticado,
    decimal DiasCobertura,
    decimal CantidadSugerida,
    string Tendencia,
    string Recomendacion,
    string Confianza);

/// <summary>
/// Forecast heuristics are deliberately explainable: three-month weighted moving average, a
/// bounded recent-vs-prior trend adjustment, and existing company/bodega replenishment limits.
/// This is a statistical baseline, not a trained neural network.
/// </summary>
public static class MotorPronosticoProducto
{
    private const decimal TendenciaMaxima = 0.30m;

    public static ResultadoPronosticoProducto Calcular(
        IReadOnlyCollection<ProductoPeriodoMetricas> historico,
        int anioFinExclusivo,
        int mesFinExclusivo,
        decimal stockActual,
        decimal stockMinimo,
        decimal stockObjetivo,
        int diasEntrega)
    {
        if (anioFinExclusivo < 2000 || mesFinExclusivo is < 1 or > 12 ||
            stockActual < 0 || stockMinimo < 0 || stockObjetivo < 0 || diasEntrega < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stockActual), "Los parámetros del pronóstico no son válidos.");
        }

        var fin = (anioFinExclusivo * 12) + mesFinExclusivo;
        var mensual = Enumerable.Range(1, 6)
            .Select(offset => fin - offset)
            .Select(periodo => historico.FirstOrDefault(item => (item.Anio * 12) + item.Mes == periodo)?.UnidadesVendidas ?? 0m)
            .ToArray();

        // monthly[0..2] are the latest three completed months; [3..5] are the preceding quarter.
        var reciente = (mensual[0] * 0.5m) + (mensual[1] * 0.3m) + (mensual[2] * 0.2m);
        var anterior = mensual.Skip(3).Average();
        var totalReciente = mensual.Take(3).Sum();
        var finPeriodo = (anioFinExclusivo * 12) + mesFinExclusivo;
        var inicioTresMeses = finPeriodo - 3;
        var ventasRecientes = historico
            .Where(item => (item.Anio * 12) + item.Mes >= inicioTresMeses && (item.Anio * 12) + item.Mes < finPeriodo)
            .ToArray();
        var importeVentasRecientes = ventasRecientes.Sum(item => item.ImporteVentas);
        var comprasRecientes = historico
            .Where(item => (item.Anio * 12) + item.Mes >= inicioTresMeses && (item.Anio * 12) + item.Mes < finPeriodo)
            .ToArray();
        var unidadesCompradasRecientes = comprasRecientes.Sum(item => item.UnidadesCompradas);
        var importeComprasRecientes = comprasRecientes.Sum(item => item.ImporteCompras);
        var variacion = anterior <= 0m
            ? (reciente > 0m ? 100m : 0m)
            : Math.Round(((mensual.Take(3).Average() - anterior) / anterior) * 100m, 2, MidpointRounding.AwayFromZero);

        var ajusteTendencia = anterior <= 0m
            ? 0m
            : Math.Clamp((mensual.Take(3).Average() - anterior) / anterior, -TendenciaMaxima, TendenciaMaxima);
        var proyeccionMensual = Math.Max(0m, reciente * (1m + ajusteTendencia));
        var promedioDiario = Math.Round(proyeccionMensual / 30.4375m, 4, MidpointRounding.AwayFromZero);
        var cobertura = promedioDiario > 0m
            ? Math.Round(stockActual / promedioDiario, 1, MidpointRounding.AwayFromZero)
            : decimal.MaxValue;
        var nivelObjetivo = Math.Max(stockObjetivo, stockMinimo + (promedioDiario * diasEntrega));
        var sugerida = Math.Max(0m, Math.Ceiling((nivelObjetivo - stockActual) * 10000m) / 10000m);

        var tendencia = variacion >= 5m ? "Crecimiento" : variacion <= -5m ? "Decrecimiento" : "Estable";
        var recomendacion = sugerida > 0m
            ? cobertura <= diasEntrega ? "Reponer pronto según plazo del proveedor." : "Planificar reposición según la demanda proyectada."
            : totalReciente <= 0m && stockActual > 0m
                ? "Sin ventas recientes; revisar inventario antes de volver a comprar."
                : variacion <= -20m && cobertura > 45m
                    ? "Ventas descendentes y cobertura alta; reducir o postergar compras."
                    : "Inventario alineado con la demanda estimada; monitorear el siguiente periodo.";

        var mesesConVenta = historico.Count(item => item.UnidadesVendidas > 0m);
        var confianza = mesesConVenta >= 9 ? "Alta" : mesesConVenta >= 4 ? "Media" : "Baja";

        return new ResultadoPronosticoProducto(
            totalReciente,
            importeVentasRecientes,
            unidadesCompradasRecientes,
            importeComprasRecientes,
            variacion,
            Math.Round(proyeccionMensual, 2, MidpointRounding.AwayFromZero),
            Math.Round(proyeccionMensual * 2m, 2, MidpointRounding.AwayFromZero),
            Math.Round(proyeccionMensual * 3m, 2, MidpointRounding.AwayFromZero),
            promedioDiario,
            cobertura,
            sugerida,
            tendencia,
            recomendacion,
            confianza);
    }
}
