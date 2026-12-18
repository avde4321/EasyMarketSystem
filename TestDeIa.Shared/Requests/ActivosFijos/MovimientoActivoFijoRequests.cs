using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.ActivosFijos;

public sealed class DepreciarActivoFijoRequest
{
    public DateOnly Periodo { get; set; }
}

public sealed class DarBajaActivoFijoRequest
{
    public DateOnly Fecha { get; set; }
    [Required, StringLength(500)]
    public string Motivo { get; set; } = string.Empty;
}
