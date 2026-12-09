namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class OrdenCompraBorradorEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid ProveedorId { get; set; }
    public Guid BodegaId { get; set; }
    public string Estado { get; set; } = "Borrador";
    public DateTimeOffset FechaCreacion { get; set; }
    public Guid UsuarioCreacionId { get; set; }
    public ICollection<OrdenCompraBorradorDetalleEntity> Detalles { get; set; } = [];
}

public sealed class OrdenCompraBorradorDetalleEntity : ITenantEntity
{
    public Guid EmpresaId { get; set; }
    public Guid Id { get; set; }
    public Guid OrdenCompraBorradorId { get; set; }
    public OrdenCompraBorradorEntity Orden { get; set; } = default!;
    public Guid ProductoId { get; set; }
    public decimal CantidadSugerida { get; set; }
}
