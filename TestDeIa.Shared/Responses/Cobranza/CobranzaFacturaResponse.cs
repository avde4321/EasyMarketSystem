namespace TestDeIa.Shared.Responses.Cobranza;

public sealed record CobranzaFacturaResponse(
    Guid FacturaId,
    Guid ClienteId,
    string ClienteNombre,
    string? ClienteEmail,
    string? ClienteTelefono,
    string NumeroComprobante,
    DateTimeOffset FechaEmision,
    DateTimeOffset FechaVence,
    decimal MontoOriginal,
    decimal SaldoActual,
    string EstadoSri);
