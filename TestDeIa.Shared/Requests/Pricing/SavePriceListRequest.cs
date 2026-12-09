using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Pricing;

public sealed class SavePriceListRequest
{
    public Guid? Id { get; set; }
    [Required, StringLength(100, MinimumLength = 2)] public string Nombre { get; set; } = string.Empty;
    [StringLength(60)] public string? SegmentoCliente { get; set; }
    public int Prioridad { get; set; }
    public DateOnly VigenteDesde { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? VigenteHasta { get; set; }
    public bool IsActive { get; set; } = true;
    [MinLength(1)] public List<SavePriceRuleRequest> Reglas { get; set; } = [];
}

public sealed class SavePriceRuleRequest
{
    [Required] public Guid ProductoId { get; set; }
    [Range(typeof(decimal), "0.0001", "999999999", ParseLimitsInInvariantCulture = true)] public decimal CantidadMinima { get; set; } = 1;
    [Range(typeof(decimal), "0", "999999999", ParseLimitsInInvariantCulture = true)] public decimal PrecioUnitario { get; set; }
}
