namespace TestDeIa.Shared.Responses.Inventario;

public sealed class InventarioConsultaResumenResponse
{
    public decimal ValorTotalInventario { get; set; }
    public int ItemsCriticos { get; set; }
    public int ProductosAgotados { get; set; }
}
