using TestDeIa.Application.Modules.Facturacion.Ports.In;
using TestDeIa.Application.Modules.Facturacion.Ports.Out;
using TestDeIa.Application.Modules.Caja.Ports.Out;
using TestDeIa.Application.Modules.Catalogos.Ports.Out;
using TestDeIa.Application.Modules.Contabilidad.Ports.In;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Shared.Requests.Facturacion;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Facturacion;
using TestDeIa.Shared.Sri;

namespace TestDeIa.Application.Modules.Facturacion.UseCases;

public sealed class FacturacionUseCase : IFacturacionUseCase
{
    private readonly IFacturacionRepository facturacionRepository;
    private readonly IFacturaBackgroundQueue facturaBackgroundQueue;
    private readonly ICatalogoRepository catalogoRepository;
    private readonly ICajaSesionRepository cajaSesionRepository;
    private readonly IContabilidadService contabilidadService;

    public FacturacionUseCase(
        IFacturacionRepository facturacionRepository,
        IFacturaBackgroundQueue facturaBackgroundQueue,
        ICatalogoRepository catalogoRepository,
        ICajaSesionRepository cajaSesionRepository,
        IContabilidadService contabilidadService)
    {
        this.facturacionRepository = facturacionRepository;
        this.facturaBackgroundQueue = facturaBackgroundQueue;
        this.catalogoRepository = catalogoRepository;
        this.cajaSesionRepository = cajaSesionRepository;
        this.contabilidadService = contabilidadService;
    }

    public Task<PagedResultResponse<PosClienteResponse>> SearchClientesAsync(string term, int skip, int take, CancellationToken cancellationToken = default)
    {
        return facturacionRepository.SearchClientesAsync(term, skip, take, cancellationToken);
    }

    public Task<PagedResultResponse<PosProductoResponse>> SearchProductosAsync(string term, int skip, int take, Guid? bodegaId = null, CancellationToken cancellationToken = default)
    {
        return facturacionRepository.SearchProductosAsync(term, skip, take, bodegaId, cancellationToken);
    }

    public Task<IReadOnlyCollection<PosPuntoEmisionResponse>> GetPuntosEmisionAsync(CancellationToken cancellationToken = default)
    {
        return facturacionRepository.GetPuntosEmisionAsync(cancellationToken);
    }

    public Task<IReadOnlyCollection<PosOperadorResponse>> GetOperadoresAsync(CancellationToken cancellationToken = default)
    {
        return facturacionRepository.GetOperadoresAsync(cancellationToken);
    }

    public async Task<FacturaEmissionResponse> EmitirFacturaAsync(EmitirFacturaRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateRequestAsync(request, cancellationToken);

        var response = await facturacionRepository.CreatePendingFacturaAsync(
            request,
            cancellationToken);

        await contabilidadService.GenerarAsientoDesdeOrigenAsync(response.FacturaId, "POS", cancellationToken);

        if (!string.Equals(response.Estado, FacturaEstado.AUTORIZADO.ToApiValue(), StringComparison.OrdinalIgnoreCase))
        {
            facturaBackgroundQueue.Enqueue(response.FacturaId);
        }

        return response;
    }

    public Task<PagedResultResponse<FacturaMonitorResponse>> GetMonitorAsync(
        string? term,
        string? tipoDocumentoId,
        string? estadoSriId,
        DateTimeOffset fechaDesde,
        DateTimeOffset fechaHasta,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        return facturacionRepository.GetMonitorAsync(term, tipoDocumentoId, estadoSriId, fechaDesde, fechaHasta, skip, take, cancellationToken);
    }

    private async Task ValidateRequestAsync(EmitirFacturaRequest request, CancellationToken cancellationToken)
    {
        if (request.BodegaId == Guid.Empty || request.ProformaId == Guid.Empty || request.OfflineOperacionId == Guid.Empty)
        {
            throw new InvalidOperationException("Los identificadores de bodega, proforma y operación offline no pueden estar vacíos.");
        }

        if (request.ClienteId == Guid.Empty)
        {
            throw new InvalidOperationException("Debe seleccionar un cliente para emitir la factura.");
        }

        if (string.IsNullOrWhiteSpace(request.Establecimiento) || request.Establecimiento.Trim().Length != 3 || !request.Establecimiento.Trim().All(char.IsDigit))
        {
            throw new InvalidOperationException("Debe seleccionar un establecimiento valido para operar el POS.");
        }

        if (string.IsNullOrWhiteSpace(request.PuntoEmision) || request.PuntoEmision.Trim().Length != 3 || !request.PuntoEmision.Trim().All(char.IsDigit))
        {
            throw new InvalidOperationException("Debe seleccionar un punto de emision valido para operar el POS.");
        }

        if (string.IsNullOrWhiteSpace(request.FormaPago) && request.Pagos.Count == 0)
        {
            throw new InvalidOperationException("La forma de pago es obligatoria.");
        }

        var paymentCodes = request.Pagos.Count == 0
            ? new[] { request.FormaPago }
            : request.Pagos.Select(payment => payment.FormaPago).ToArray();
        var formasPago = paymentCodes
            .Select(SriCatalogCodes.NormalizeFormaPagoCode)
            .ToArray();
        if (formasPago.Any(code => code is null))
        {
            throw new InvalidOperationException("La forma de pago seleccionada no esta disponible en el catalogo activo.");
        }

        foreach (var code in formasPago.Distinct(StringComparer.Ordinal))
        {
            if (!await catalogoRepository.ExistsActiveItemAsync("FORMA_PAGO_SRI", code!, cancellationToken))
                throw new InvalidOperationException("La forma de pago seleccionada no esta disponible en el catalogo activo.");
        }

        if (request.Pagos.Any(payment => payment.Monto <= 0m) ||
            request.Pagos.Sum(payment => payment.Monto) > 999999999m)
        {
            throw new InvalidOperationException("Los pagos deben tener montos mayores a cero y dentro del limite permitido.");
        }

        if (request.Items.Count == 0)
        {
            throw new InvalidOperationException("La factura debe tener al menos un producto.");
        }

        if (request.Items.Any(item => item.ProductoId == Guid.Empty || item.Cantidad <= 0 || item.Descuento < 0 ||
            item.UsuarioIdOperador == Guid.Empty || item.PrecioUnitarioOverride < 0))
        {
            throw new InvalidOperationException("La factura contiene productos invalidos.");
        }

        if (request.MontoRecibido.HasValue && request.MontoRecibido.Value < 0)
        {
            throw new InvalidOperationException("El efectivo recibido no puede ser negativo.");
        }

        if (request.VueltoEntregado.HasValue && request.VueltoEntregado.Value < 0)
        {
            throw new InvalidOperationException("El vuelto entregado no puede ser negativo.");
        }

        if (!formasPago.Contains(SriCatalogCodes.FormaPagoEfectivo, StringComparer.Ordinal) &&
            (request.MontoRecibido.HasValue || request.VueltoEntregado.HasValue))
        {
            throw new InvalidOperationException("El efectivo recibido y el vuelto solo aplican para pagos en efectivo.");
        }

        if (!await cajaSesionRepository.HasActiveSessionAsync(cancellationToken))
        {
            throw new InvalidOperationException("Debes abrir una caja antes de facturar en el POS.");
        }
    }
}

