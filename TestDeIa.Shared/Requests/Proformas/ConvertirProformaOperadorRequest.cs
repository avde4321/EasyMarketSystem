namespace TestDeIa.Shared.Requests.Proformas;

public sealed class ConvertirProformaOperadorRequest
{
    public Guid ProformaDetalleId { get; set; }

    public Guid UsuarioIdOperador { get; set; }
}
