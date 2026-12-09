namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class SecurityUserEmpresaEntity : ITenantEntity
{
    public Guid SecurityUserId { get; set; }

    public SecurityUserEntity SecurityUser { get; set; } = default!;

    public Guid EmpresaId { get; set; }

    public EmpresaEmisoraEntity Empresa { get; set; } = default!;

    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
}
