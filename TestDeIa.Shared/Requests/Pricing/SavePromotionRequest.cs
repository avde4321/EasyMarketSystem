using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Pricing;

public sealed class SavePromotionRequest
{
    public Guid? Id { get; set; }
    [Required, StringLength(120, MinimumLength = 2)] public string Nombre { get; set; } = string.Empty;
    [StringLength(60)] public string? SegmentoCliente { get; set; }
    public DateTimeOffset VigenteDesde { get; set; }
    public DateTimeOffset VigenteHasta { get; set; }
    [Required, RegularExpression("^(Porcentaje|MontoFijo)$")] public string TipoBeneficio { get; set; } = "Porcentaje";
    [Range(typeof(decimal), "0.01", "999999999", ParseLimitsInInvariantCulture = true)] public decimal ValorBeneficio { get; set; }
    public bool IsActive { get; set; } = true;
    [MinLength(1)] public List<SavePromotionLineRequest> Productos { get; set; } = [];
}

public sealed class SavePromotionLineRequest
{
    [Required] public Guid ProductoId { get; set; }
    [Range(typeof(decimal), "0.0001", "999999999", ParseLimitsInInvariantCulture = true)] public decimal CantidadRequerida { get; set; } = 1;
}
