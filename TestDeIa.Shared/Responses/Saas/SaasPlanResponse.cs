namespace TestDeIa.Shared.Responses.Saas;

public sealed record SaasPlanResponse(
    int Id,
    string Nombre,
    int LimiteFacturasMensuales,
    int LimiteUsuarios,
    int LimiteSucursales,
    bool PermiteModuloSRI,
    bool PermiteModuloKardexAvanzado,
    decimal PrecioMensual,
    bool EsActivo,
    bool PermiteMultiempresa = false)
{
    public decimal IvaMensual => SaasPlanPricing.Iva(PrecioMensual);
    public decimal TotalMensual => SaasPlanPricing.Total(PrecioMensual);
}

public static class SaasPlanPricing
{
    // Tarifa general aplicada a estos planes en Ecuador. Revisar al cambiar la normativa.
    public const decimal IvaPorcentaje = 15m;
    public static decimal Iva(decimal baseImponible) => Math.Round(baseImponible * IvaPorcentaje / 100m, 2, MidpointRounding.AwayFromZero);
    public static decimal Total(decimal baseImponible) => baseImponible + Iva(baseImponible);
}
