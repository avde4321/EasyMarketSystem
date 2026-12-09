namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class WebhookDeliveryEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid SubscriptionId { get; set; }
    public WebhookSubscriptionEntity Subscription { get; set; } = default!;
    public Guid EventId { get; set; }
    public string Evento { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public string Estado { get; set; } = "Pendiente";
    public int Intentos { get; set; }
    public DateTimeOffset ProximoIntentoAt { get; set; }
    public DateTimeOffset? EntregadoAt { get; set; }
    public int? RespuestaHttp { get; set; }
    public string? RespuestaResumen { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
