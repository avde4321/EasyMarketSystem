using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Inventario;

public sealed class AbrirConteoInventarioRequest
{
    [Required]
    public Guid BodegaId { get; set; }
    [StringLength(250)]
    public string? Observacion { get; set; }
    public List<Guid> ProductoIds { get; set; } = [];
}

public sealed class RegistrarConteoInventarioRequest
{
    [Required]
    public Guid ConteoId { get; set; }
    public List<RegistrarConteoInventarioItemRequest> Items { get; set; } = [];
}

public sealed class RegistrarConteoInventarioItemRequest
{
    [Required]
    public Guid ProductoId { get; set; }
    [Range(typeof(decimal), "0", "999999999", ParseLimitsInInvariantCulture = true)]
    public decimal CantidadContada { get; set; }
}

public sealed class ConteoInventarioResponse
{
    public Guid Id { get; set; }
    public Guid BodegaId { get; set; }
    public string Bodega { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public DateTimeOffset FechaApertura { get; set; }
    public Guid? UsuarioAprobacionId { get; set; }
    public List<ConteoInventarioDetalleResponse> Detalles { get; set; } = [];
}

public sealed class ConteoInventarioDetalleResponse
{
    public Guid ProductoId { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Producto { get; set; } = string.Empty;
    public decimal StockTeorico { get; set; }
    public decimal? CantidadContada { get; set; }
    public decimal Diferencia { get; set; }
}
