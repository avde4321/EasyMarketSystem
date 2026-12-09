namespace TestDeIa.Shared.Responses.Alertas;

public sealed record AlertaResponse(
    Guid Id,
    string Severidad,
    string Modulo,
    string Titulo,
    string Detalle,
    string Enlace,
    string Estado,
    DateTimeOffset DetectadaAt);
