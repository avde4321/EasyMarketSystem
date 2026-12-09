namespace TestDeIa.Shared.Requests.Auditoria;

public sealed class AuditoriaConfiguracionRequest
{
    public decimal DescuentoMaximoSinAprobacion { get; set; } = 10m;
    public bool RequerirPinParaCambioPrecio { get; set; } = true;
    public bool RequerirPinParaAjusteInventario { get; set; } = true;
    public bool RequerirPinParaAnulacion { get; set; } = true;
}
