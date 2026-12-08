namespace TestDeIa.Infrastructure.Adapters.Out.Retenciones;

/// <summary>
/// Rates used for automatic retention drafts. Unknown codes are deliberately rejected:
/// the applicable rate depends on the current SRI code and taxpayer/payment conditions.
/// </summary>
internal static class SriWithholdingRateCatalog
{
    public static decimal ResolveIncomeTaxPercent(string code) => code.Trim().ToUpperInvariant() switch
    {
        "312" => 2m,
        "343" => 1m,
        "312A" => 1m,
        "312C" => 1.75m,
        "307" => 3m,
        "309" => 3m,
        "303A" => 5m,
        "303" => 10m,
        "304" => 10m,
        "310" => 1m,
        _ => throw new InvalidOperationException($"El código de retención de renta '{code}' no tiene una tarifa automática validada. Revise el catálogo vigente del SRI y configure la retención manualmente.")
    };

    public static decimal ResolveVatPercent(string code) => code.Trim() switch
    {
        "3430" => 30m,
        "3440" => 70m,
        "3450" => 100m,
        _ => throw new InvalidOperationException($"El código de retención de IVA '{code}' no tiene una tarifa automática validada. Revise el catálogo vigente del SRI y configure la retención manualmente.")
    };
}
