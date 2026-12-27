using System.Globalization;

namespace TestDeIa.Client.Components.DesignSystem;

public static class EmMoney
{
    public static string Format(decimal amount) => "$" + amount.ToString("#,##0.00;-#,##0.00", CultureInfo.InvariantCulture);
    public static string Format(decimal? amount) => amount.HasValue ? Format(amount.Value) : "—";
}
