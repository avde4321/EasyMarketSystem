namespace TestDeIa.Shared.Responses.Inventario;

public sealed class ProductoInventarioListaResponse
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public Guid? CategoriaId { get; set; }
    public string UnidadMedida { get; set; } = string.Empty;
    public string NaturalezaItem { get; set; } = string.Empty;
    public decimal StockActual { get; set; }
    public decimal? StockMinimo { get; set; }
    public decimal CostoPromedio { get; set; }
    public bool ControlaStock { get; set; }
}
