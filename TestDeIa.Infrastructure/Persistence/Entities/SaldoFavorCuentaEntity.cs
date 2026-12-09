namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class SaldoFavorCuentaEntity : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public Guid ClienteId { get; set; }
    public decimal SaldoActual { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
