namespace TestDeIa.Domain.Modules.Inventario;

/// <summary>Calcula una propuesta explicable usando salidas de venta del Kardex, mínimo, objetivo y plazo de abastecimiento.</summary>
public static class CalculoReposicion
{
    public static (decimal PromedioDiario, decimal DiasCobertura, decimal CantidadSugerida) Calcular(
        decimal unidadesVendidas,
        int diasAnalizados,
        decimal stockActual,
        decimal stockMinimo,
        decimal stockObjetivo,
        int diasEntrega)
    {
        if (diasAnalizados <= 0 || unidadesVendidas < 0 || stockActual < 0 || stockMinimo < 0 || stockObjetivo < 0 || diasEntrega < 0)
            throw new ArgumentOutOfRangeException(nameof(diasAnalizados), "Los valores de reposición deben ser positivos.");
        var promedio = unidadesVendidas / diasAnalizados;
        var cobertura = promedio > 0 ? Math.Round(stockActual / promedio, 1) : decimal.MaxValue;
        var target = Math.Max(stockObjetivo, stockMinimo + promedio * diasEntrega);
        var sugerida = Math.Max(0m, Math.Ceiling((target - stockActual) * 10000m) / 10000m);
        return (Math.Round(promedio, 4), cobertura, sugerida);
    }
}
