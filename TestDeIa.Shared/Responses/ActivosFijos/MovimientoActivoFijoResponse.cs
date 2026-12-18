namespace TestDeIa.Shared.Responses.ActivosFijos;

public sealed record MovimientoActivoFijoResponse(Guid Id, string Tipo, DateOnly? Periodo, DateOnly Fecha,
    decimal Importe, string? Motivo, Guid UsuarioId);
