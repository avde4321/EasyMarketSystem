namespace TestDeIa.Shared.Responses.Cobranza;

public sealed record CobranzaGestionResponse(
    Guid Id,
    Guid ClienteId,
    Guid FacturaId,
    string TipoGestion,
    string? Etapa,
    string? Canal,
    string Estado,
    string? Resultado,
    DateTimeOffset FechaGestion,
    DateOnly? PromesaFechaPago,
    decimal? PromesaMonto,
    string? Observacion);
