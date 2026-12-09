namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class ApiKeyEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string HashLlave { get; set; } = string.Empty;
    public string PrefijoVisible { get; set; } = string.Empty;
    public string ScopesJson { get; set; } = "[]";
    public DateTimeOffset? ExpiraAt { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RevocadaAt { get; set; }
}
