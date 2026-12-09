namespace TestDeIa.Shared.Responses.Pricing;

public sealed record PriceListResponse(Guid Id, string Nombre, string? SegmentoCliente, int Prioridad, DateOnly VigenteDesde,
    DateOnly? VigenteHasta, bool IsActive, IReadOnlyList<PriceRuleResponse> Reglas);
public sealed record PriceRuleResponse(Guid ProductoId, string ProductoNombre, string ProductoCodigo, decimal CantidadMinima, decimal PrecioUnitario);
