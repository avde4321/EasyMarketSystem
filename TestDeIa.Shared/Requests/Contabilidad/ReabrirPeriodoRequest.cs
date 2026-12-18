using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Contabilidad;

public sealed class ReabrirPeriodoRequest
{
    [Range(2000, 2100)] public int Anio { get; set; }
    [Range(1, 12)] public int Mes { get; set; }
    [Required, MinLength(10), MaxLength(500)] public string Motivo { get; set; } = "";
}
