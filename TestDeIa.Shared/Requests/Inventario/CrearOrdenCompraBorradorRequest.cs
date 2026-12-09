using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Inventario;

public sealed class CrearOrdenCompraBorradorRequest
{
    [Required]
    public Guid BodegaId { get; set; }
    [Required]
    public Guid ProveedorId { get; set; }
    public List<CrearOrdenCompraBorradorItemRequest> Items { get; set; } = [];
}

public sealed class CrearOrdenCompraBorradorItemRequest
{
    [Required]
    public Guid ProductoId { get; set; }
    [Range(typeof(decimal), "0.0001", "999999999", ParseLimitsInInvariantCulture = true)]
    public decimal Cantidad { get; set; }
}

public sealed class CrearOrdenCompraBorradorResponse
{
    public Guid OrdenId { get; set; }
    public string Estado { get; set; } = "Borrador";
    public int Items { get; set; }
}

public sealed class ActualizarParametrosReposicionRequest
{
    [Required]
    public Guid BodegaId { get; set; }
    public Guid? ProveedorId { get; set; }
    [Range(typeof(decimal), "0", "999999999", ParseLimitsInInvariantCulture = true)]
    public decimal StockMinimo { get; set; }
    [Range(typeof(decimal), "0", "999999999", ParseLimitsInInvariantCulture = true)]
    public decimal StockObjetivo { get; set; }
    [Range(0, 3650)]
    public int DiasEntregaProveedor { get; set; }
}
