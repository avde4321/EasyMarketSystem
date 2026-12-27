namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class ContextualPinEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid SupervisorId { get; set; }
    public Guid RecipientId { get; set; }
    public string Purpose { get; set; } = "";
    public string PinHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    // 0 = active, 1 = used, 2 = revoked. Concurrency token prevents double consumption.
    public int State { get; set; }
}
