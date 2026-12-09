namespace TestDeIa.Shared.Responses.Pricing;

public sealed record PromotionResponse(Guid Id, string Nombre, string? SegmentoCliente, DateTimeOffset VigenteDesde,
    DateTimeOffset VigenteHasta, string TipoBeneficio, decimal ValorBeneficio, bool IsActive,
    IReadOnlyList<PromotionLineResponse> Productos);
public sealed record PromotionLineResponse(Guid ProductoId, string ProductoNombre, string ProductoCodigo, decimal CantidadRequerida);
