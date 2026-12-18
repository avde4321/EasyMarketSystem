using TestDeIa.Domain.Modules.ActivosFijos.Enums;

namespace TestDeIa.Application.Modules.ActivosFijos.UseCases;

public static class ActivoFijoLifecycle
{
    // Straight-line monthly depreciation starts in the month following acquisition.
    public static decimal Calcular(EstadoActivoFijo estado, DateOnly adquisicion, decimal costo, decimal residual,
        int vidaAnios, DateOnly periodo, DateOnly? ultimoPeriodo, decimal acumulado, DateOnly hoy)
    {
        if (estado != EstadoActivoFijo.Activo) throw new InvalidOperationException("Solo se deprecian activos activos.");
        var inicio = new DateOnly(adquisicion.Year, adquisicion.Month, 1).AddMonths(1);
        if (periodo.Day != 1 || periodo != (ultimoPeriodo?.AddMonths(1) ?? inicio) || periodo > new DateOnly(hoy.Year, hoy.Month, 1))
            throw new InvalidOperationException("El período debe ser mensual, consecutivo y no futuro.");
        if (vidaAnios <= 0 || costo <= residual || acumulado < 0 || acumulado >= costo - residual)
            throw new InvalidOperationException("El activo no tiene base depreciable disponible.");
        var restante = costo - residual - acumulado;
        var mensual = decimal.Round((costo - residual) / (vidaAnios * 12m), 2, MidpointRounding.AwayFromZero);
        // Absorb rounding in the final useful-life month.
        var importe = periodo >= inicio.AddMonths(checked(vidaAnios * 12 - 1)) ? restante : Math.Min(mensual, restante);
        if (importe <= 0) throw new InvalidOperationException("La depreciación mensual es inferior a la precisión monetaria.");
        return importe;
    }

    public static string ValidarBaja(EstadoActivoFijo estado, DateOnly adquisicion, DateOnly fecha,
        DateOnly? ultimoPeriodo, string? motivo, DateOnly hoy)
    {
        if (estado == EstadoActivoFijo.DadoDeBaja) throw new InvalidOperationException("El activo ya fue dado de baja.");
        if (fecha < adquisicion || fecha > hoy || (ultimoPeriodo.HasValue && fecha < ultimoPeriodo.Value))
            throw new InvalidOperationException("La fecha de baja no es válida.");
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length > 500)
            throw new InvalidOperationException("Ingresa un motivo de baja de hasta 500 caracteres.");
        return motivo.Trim();
    }
}
