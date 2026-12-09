namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class PromocionPrecioEntity : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? SegmentoCliente { get; set; }
    public DateTimeOffset VigenteDesde { get; set; }
    public DateTimeOffset VigenteHasta { get; set; }
    public string TipoBeneficio { get; set; } = "Porcentaje";
    public decimal ValorBeneficio { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<PromocionPrecioDetalleEntity> Detalles { get; set; } = [];
}
