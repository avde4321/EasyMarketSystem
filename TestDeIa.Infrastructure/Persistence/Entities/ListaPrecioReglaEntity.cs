namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class ListaPrecioReglaEntity : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public Guid ListaPrecioId { get; set; }
    public Guid ProductoId { get; set; }
    public decimal CantidadMinima { get; set; }
    public decimal PrecioUnitario { get; set; }
    public ListaPrecioEntity ListaPrecio { get; set; } = default!;
}
