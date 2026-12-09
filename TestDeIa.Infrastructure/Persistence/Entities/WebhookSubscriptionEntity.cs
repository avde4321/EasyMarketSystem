namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class WebhookSubscriptionEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string UrlDestino { get; set; } = string.Empty;
    public string SecretoProtegido { get; set; } = string.Empty;
    public string EventosJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}
