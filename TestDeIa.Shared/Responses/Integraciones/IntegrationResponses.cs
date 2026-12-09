namespace TestDeIa.Shared.Responses.Integraciones;
public sealed record ApiKeyResponse(Guid Id, string Nombre, string PrefijoVisible, IReadOnlyList<string> Scopes, DateTimeOffset? ExpiraAt, bool IsActive, DateTimeOffset CreatedAt, string? Key = null);
public sealed record WebhookSubscriptionResponse(Guid Id, string Nombre, string UrlDestino, IReadOnlyList<string> Eventos, bool IsActive, DateTimeOffset CreatedAt);
public sealed record WebhookDeliveryResponse(Guid Id, string Evento, string Estado, int Intentos, DateTimeOffset ProximoIntentoAt, DateTimeOffset? EntregadoAt, int? RespuestaHttp, string? RespuestaResumen, DateTimeOffset CreatedAt);
public sealed record ExternalProductResponse(Guid Id, string Codigo, string Nombre, string Unidad, decimal Precio, decimal PorcentajeIva, bool ControlaStock, decimal Existencia);
public sealed record ExternalOrderResponse(Guid ProformaId, string Secuencial, string Estado, decimal Total, string? ReferenciaExterna);
