using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Pricing;

public sealed class PriceCartRequest
{
    [Required] public Guid ClienteId { get; set; }
    [Required, MinLength(1)] public List<PriceCartLineRequest> Items { get; set; } = [];
}

public sealed class PriceCartLineRequest
{
    [Required] public Guid ProductoId { get; set; }
    [Range(typeof(decimal), "0.0001", "999999999", ParseLimitsInInvariantCulture = true)] public decimal Cantidad { get; set; }
}
