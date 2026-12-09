namespace TestDeIa.Shared.Responses.Alertas;

public sealed record AlertaResumenResponse(int Criticas, int Advertencias, int Informativas, int TotalActivas, DateTimeOffset EvaluadoAt);
