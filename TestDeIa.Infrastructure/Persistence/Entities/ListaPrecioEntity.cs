namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class ListaPrecioEntity : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? SegmentoCliente { get; set; }
    public int Prioridad { get; set; }
    public DateOnly VigenteDesde { get; set; }
    public DateOnly? VigenteHasta { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<ListaPrecioReglaEntity> Reglas { get; set; } = [];
}
