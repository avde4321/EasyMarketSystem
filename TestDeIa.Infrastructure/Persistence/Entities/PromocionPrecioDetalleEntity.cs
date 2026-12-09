namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class PromocionPrecioDetalleEntity : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public Guid PromocionId { get; set; }
    public Guid ProductoId { get; set; }
    public decimal CantidadRequerida { get; set; }
    public PromocionPrecioEntity Promocion { get; set; } = default!;
}
