using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Cobranza;

public sealed class RegistrarPromesaPagoRequest
{
    [Required]
    public Guid FacturaId { get; set; }
    [Required]
    public DateOnly FechaPrometida { get; set; }
    [Range(typeof(decimal), "0.01", "999999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal MontoPrometido { get; set; }
    [StringLength(1000)]
    public string? Observacion { get; set; }
}
