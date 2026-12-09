namespace TestDeIa.Shared.Responses.Inventario;

public sealed class SugerenciaReposicionResponse
{
    public Guid ProductoId { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Producto { get; set; } = string.Empty;
    public Guid BodegaId { get; set; }
    public string Bodega { get; set; } = string.Empty;
    public Guid? ProveedorId { get; set; }
    public string Proveedor { get; set; } = string.Empty;
    public decimal StockActual { get; set; }
    public decimal StockMinimo { get; set; }
    public decimal StockObjetivo { get; set; }
    public int DiasEntregaProveedor { get; set; }
    public decimal SalidaPromedioDiaria { get; set; }
    public decimal DiasCobertura { get; set; }
    public decimal CantidadSugerida { get; set; }
}
