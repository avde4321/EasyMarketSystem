using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Inventario;

public sealed class CancelarConteoRequest
{
    [Required, StringLength(250)]
    public string Motivo { get; set; } = string.Empty;
}
