namespace TestDeIa.Shared.Responses.Inventario;

public sealed class BodegaStockConsultaResponse
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public bool EsPrincipal { get; set; }
}
