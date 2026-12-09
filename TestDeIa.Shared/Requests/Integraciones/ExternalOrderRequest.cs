namespace TestDeIa.Shared.Requests.Integraciones;
public sealed class ExternalOrderRequest { public Guid ClienteId { get; set; } public Guid BodegaId { get; set; } public string? ReferenciaExterna { get; set; } public List<ExternalOrderLineRequest> Items { get; set; } = []; }
public sealed class ExternalOrderLineRequest { public Guid ProductoId { get; set; } public decimal Cantidad { get; set; } }
