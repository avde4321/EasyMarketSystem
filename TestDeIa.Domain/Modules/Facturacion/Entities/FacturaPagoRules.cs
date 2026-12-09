namespace TestDeIa.Domain.Modules.Facturacion.Entities;

public static class FacturaPagoRules
{
    public static bool CoversInvoiceTotal(decimal total, IEnumerable<FacturaFormaPago> payments)
    {
        var entries = payments.ToArray();
        return total >= 0m && entries.Length > 0 && entries.All(item => !string.IsNullOrWhiteSpace(item.Codigo) && item.Monto > 0m) &&
               Math.Abs(entries.Sum(item => item.Monto) - total) <= 0.01m;
    }
}
