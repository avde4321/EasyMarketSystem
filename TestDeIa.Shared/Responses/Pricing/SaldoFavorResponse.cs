namespace TestDeIa.Shared.Responses.Pricing;

public sealed record SaldoFavorResponse(Guid ClienteId, decimal SaldoActual,
    IReadOnlyList<SaldoFavorMovimientoResponse> Movimientos);
public sealed record SaldoFavorMovimientoResponse(DateTimeOffset Fecha, string Tipo, string Referencia,
    decimal Monto, decimal SaldoPosterior);
