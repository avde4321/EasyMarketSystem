namespace TestDeIa.Shared.Requests.Proformas;

public sealed class ConvertirProformaAFacturaDto
{
    public Guid ProformaId { get; set; }

    public Guid PuntoEmisionId { get; set; }

    public string FormaPagoId { get; set; } = string.Empty;

    public decimal? MontoRecibido { get; set; }

    public decimal? VueltoEntregado { get; set; }

    public Guid UsuarioId { get; set; }

    public IReadOnlyCollection<ConvertirProformaOperadorRequest> OperadoresServicios { get; set; } = Array.Empty<ConvertirProformaOperadorRequest>();
}
