namespace TestDeIa.Domain.Modules.Facturacion.Entities;

public sealed record FacturaFormaPago(string Codigo, decimal Monto, bool EsCredito = false);
