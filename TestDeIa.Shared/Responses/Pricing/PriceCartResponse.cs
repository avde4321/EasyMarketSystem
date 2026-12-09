namespace TestDeIa.Shared.Responses.Pricing;

public sealed record PriceCartResponse(IReadOnlyList<PriceCartLineResponse> Items, decimal AhorroPromociones);
public sealed record PriceCartLineResponse(Guid ProductoId, decimal Cantidad, decimal PrecioBase, decimal PrecioAplicado,
    decimal DescuentoPromocion, string? ListaPrecio, IReadOnlyList<string> Promociones);
