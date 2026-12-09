namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class ConteoInventarioEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid BodegaId { get; set; }
    public BodegaEntity Bodega { get; set; } = default!;
    public string? Concepto { get; set; }
    public string Estado { get; set; } = "Abierto";
    public string? Observacion { get; set; }
    public DateTimeOffset FechaApertura { get; set; }
    public Guid UsuarioAperturaId { get; set; }
    public DateTimeOffset? FechaAprobacion { get; set; }
    public Guid? UsuarioAprobacionId { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public ICollection<ConteoInventarioDetalleEntity> Detalles { get; set; } = [];
}

public sealed class ConteoInventarioDetalleEntity : ITenantEntity
{
    public Guid EmpresaId { get; set; }
    public Guid Id { get; set; }
    public Guid ConteoInventarioId { get; set; }
    public ConteoInventarioEntity Conteo { get; set; } = default!;
    public Guid ProductoId { get; set; }
    public ProductoEntity Producto { get; set; } = default!;
    public decimal StockTeorico { get; set; }
    public decimal? CantidadContada { get; set; }
    public decimal Diferencia { get; set; }
}
