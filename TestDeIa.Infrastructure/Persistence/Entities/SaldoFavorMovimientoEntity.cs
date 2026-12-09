namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class SaldoFavorMovimientoEntity : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public Guid CuentaId { get; set; }
    public Guid ClienteId { get; set; }
    public Guid? NotaCreditoId { get; set; }
    public Guid? FacturaId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string ClaveIdempotencia { get; set; } = string.Empty;
    public decimal Monto { get; set; }
    public decimal SaldoPosterior { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
