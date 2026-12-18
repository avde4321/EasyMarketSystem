using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Inventario;

public sealed class RevertirTransferenciaRequest
{
    [Required, StringLength(200)]
    public string Motivo { get; set; } = string.Empty;
}
