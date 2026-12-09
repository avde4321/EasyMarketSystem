using TestDeIa.Domain.Modules.Financiero.Enums;

namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class SriComprobanteRecibidoEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid LoteId { get; set; }
    public SriRecibidoLoteEntity Lote { get; set; } = default!;
    public TipoComprobanteRecibidoSri TipoDocumento { get; set; }
    public EstadoConciliacionSri EstadoConciliacion { get; set; }
    public string ClaveAcceso { get; set; } = string.Empty;
    public string? NumeroAutorizacion { get; set; }
    public string RucEmisor { get; set; } = string.Empty;
    public string RazonSocialEmisor { get; set; } = string.Empty;
    public string RucReceptor { get; set; } = string.Empty;
    public string CodigoDocumento { get; set; } = string.Empty;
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
    public string? XmlContenido { get; set; }
    public Guid? CompraId { get; set; }
    public Guid? FacturaId { get; set; }
    public Guid? RetencionEmitidaId { get; set; }
    public bool EsAnulado { get; set; }
    public string? ObservacionConciliacion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}
