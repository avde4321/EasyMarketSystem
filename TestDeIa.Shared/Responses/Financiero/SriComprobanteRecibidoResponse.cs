namespace TestDeIa.Shared.Responses.Financiero;

public sealed class SriComprobanteRecibidoResponse
{
    public Guid Id { get; set; }
    public Guid LoteId { get; set; }
    public byte TipoDocumento { get; set; }
    public string TipoDocumentoNombre { get; set; } = string.Empty;
    public byte Estado { get; set; }
    public string EstadoNombre { get; set; } = string.Empty;
    public string ClaveAcceso { get; set; } = string.Empty;
    public string? NumeroAutorizacion { get; set; }
    public string RucEmisor { get; set; } = string.Empty;
    public string RazonSocialEmisor { get; set; } = string.Empty;
    public string RucReceptor { get; set; } = string.Empty;
    public string NumeroDocumento { get; set; } = string.Empty;
    public string? NumeroDocumentoSustento { get; set; }
    public DateTimeOffset FechaEmision { get; set; }
    public decimal BaseIva0 { get; set; }
    public decimal BaseIva5 { get; set; }
    public decimal BaseIva8 { get; set; }
    public decimal BaseIva15 { get; set; }
    public decimal IvaTotal { get; set; }
    public decimal Total { get; set; }
    public decimal RetencionRentaRecibida { get; set; }
    public decimal RetencionIvaRecibida { get; set; }
    public Guid? CompraId { get; set; }
    public Guid? FacturaId { get; set; }
    public Guid? RetencionEmitidaId { get; set; }
    public string? ObservacionConciliacion { get; set; }
    public bool PuedeRegistrarCompra { get; set; }
    public bool PuedeCrearRetencion { get; set; }
}
