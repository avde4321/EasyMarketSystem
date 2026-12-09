using System.ComponentModel.DataAnnotations;
using TestDeIa.Shared.Requests.Auditoria;

namespace TestDeIa.Shared.Requests.Facturacion;

public sealed class EmitirFacturaRequest
{
    /// <summary>Indica que esta factura se emite desde una proforma pendiente y debe vincularse a ella en la misma transacción.</summary>
    public Guid? ProformaId { get; set; }

    /// <summary>Identificador estable de una operación POS offline; solo se usa para idempotencia del servidor.</summary>
    public Guid? OfflineOperacionId { get; set; }

    [Required]
    public Guid ClienteId { get; set; }

    public Guid? BodegaId { get; set; }

    [Required(ErrorMessage = "El establecimiento es obligatorio.")]
    [StringLength(3, MinimumLength = 3, ErrorMessage = "El establecimiento debe tener 3 digitos.")]
    public string Establecimiento { get; set; } = string.Empty;

    [Required(ErrorMessage = "El punto de emision es obligatorio.")]
    [StringLength(3, MinimumLength = 3, ErrorMessage = "El punto de emision debe tener 3 digitos.")]
    public string PuntoEmision { get; set; } = string.Empty;

    [Required(ErrorMessage = "La forma de pago es obligatoria.")]
    [StringLength(60, ErrorMessage = "La forma de pago no puede superar 60 caracteres.")]
    public string FormaPago { get; set; } = "01";

    [StringLength(300, ErrorMessage = "La observacion no puede superar 300 caracteres.")]
    public string? Observacion { get; set; }

    [Range(0, 999999999, ErrorMessage = "El efectivo recibido no puede ser negativo.")]
    public decimal? MontoRecibido { get; set; }

    [Range(0, 999999999, ErrorMessage = "El vuelto entregado no puede ser negativo.")]
    public decimal? VueltoEntregado { get; set; }

    [Range(0, 999999999, ErrorMessage = "El saldo a favor aplicado no puede ser negativo.")]
    public decimal SaldoFavorAplicado { get; set; }

    /// <summary>Pagos combinados. Si se omite, se conserva compatibilidad con FormaPago/SaldoFavorAplicado.</summary>
    public IReadOnlyCollection<EmitirFacturaPagoRequest> Pagos { get; set; } = [];

    [Required]
    public IReadOnlyCollection<EmitirFacturaDetalleRequest> Items { get; set; } = [];

    public AutorizarAccionRequest? AutorizacionSupervisor { get; set; }
}

public sealed class EmitirFacturaPagoRequest
{
    [Required, StringLength(2, MinimumLength = 2)]
    public string FormaPago { get; set; } = "01";

    [Range(0.01, 999999999)]
    public decimal Monto { get; set; }
    public bool EsCredito { get; set; }

    [StringLength(80)] public string? LoteNumero { get; set; }
    [StringLength(80)] public string? VoucherNumero { get; set; }
    [StringLength(120)] public string? BancoNombre { get; set; }
    [StringLength(120)] public string? NumeroReferencia { get; set; }
}

public sealed class EmitirFacturaDetalleRequest
{
    [Required]
    public Guid ProductoId { get; set; }

    [Range(0.0001, 999999999, ErrorMessage = "La cantidad debe ser mayor a cero.")]
    public decimal Cantidad { get; set; }

    [Range(0, 999999999, ErrorMessage = "El descuento no puede ser negativo.")]
    public decimal Descuento { get; set; }

    [Range(0, 999999999, ErrorMessage = "El precio unitario no puede ser negativo.")]
    public decimal? PrecioUnitarioOverride { get; set; }

    public Guid? UsuarioIdOperador { get; set; }
}
