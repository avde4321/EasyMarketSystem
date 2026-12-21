using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using TestDeIa.Client.Services.Caja;
using TestDeIa.Client.Services.Clientes;
using TestDeIa.Client.Services.Catalogos;
using TestDeIa.Client.Services.Facturacion;
using TestDeIa.Shared.Requests.Pricing;
using TestDeIa.Client.Services.OfflinePos;
using TestDeIa.Client.Services.Proformas;
using TestDeIa.Client.Services.Empresa;
using TestDeIa.Client.Services;
using TestDeIa.Shared.Requests.Clientes;
using TestDeIa.Shared.Requests.Facturacion;
using TestDeIa.Shared.Requests.Auditoria;
using TestDeIa.Shared.Requests.OfflinePos;
using TestDeIa.Shared.Responses.Catalogos;
using TestDeIa.Shared.Responses.Caja;
using TestDeIa.Shared.Responses.Facturacion;
using TestDeIa.Shared.Responses.OfflinePos;
using TestDeIa.Shared.Responses.Proformas;
using TestDeIa.Shared.Security;
using TestDeIa.Shared.Sri;
using TestDeIa.Shared.Requests.Hardware;

namespace TestDeIa.Client.Pages;

public partial class FacturacionPos : IDisposable
{
    [Inject]
    private FacturacionApiClient FacturacionApiClient { get; set; } = default!;

    [Inject]
    private PricingApiClient PricingApiClient { get; set; } = default!;

    [Inject]
    private CatalogosApiClient CatalogosApiClient { get; set; } = default!;

    [Inject]
    private ClientesApiClient ClientesApiClient { get; set; } = default!;

    [Inject]
    private CajaApiClient CajaApiClient { get; set; } = default!;

    [Inject]
    private ILogger<FacturacionPos> Logger { get; set; } = default!;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = default!;

    [Inject]
    private PopupNotificationService PopupNotificationService { get; set; } = default!;

    [Inject]
    private PosOfflineApiClient PosOfflineApiClient { get; set; } = default!;

    [Inject]
    private EmpresaSessionService EmpresaSessionService { get; set; } = default!;

    [Inject]
    private ProformasApiClient ProformasApiClient { get; set; } = default!;

    [Inject]
    private IJSRuntime JsRuntime { get; set; } = default!;

    [Inject]
    private PosHardwareService PosHardwareService { get; set; } = default!;

    [CascadingParameter]
    private Task<AuthenticationState>? AuthenticationStateTask { get; set; }

    private readonly List<PosClienteResponse> clienteResults = [];
    private readonly List<PosProductoResponse> productoResults = [];
    private readonly List<PosPuntoEmisionResponse> puntosEmision = [];
    private readonly List<PosOperadorResponse> operadores = [];
    private Guid? administradorOperadorPredeterminado;
    private string? operadoresErrorMessage;
    private readonly List<CatalogoItemResponse> formasPago = [];
    private readonly List<EmitirFacturaPagoRequest> pagos = [new() { FormaPago = "01" }];
    private readonly List<CartItemModel> cartItems = [];
    private string clienteSearchTerm = string.Empty;
    private string productoSearchTerm = string.Empty;
    private PosClienteResponse? selectedCliente;
    private PosPuntoEmisionResponse? selectedPuntoEmision;
    private string formaPago = "01";
    private string? observacion;
    private decimal? efectivoRecibido;
    private bool isSubmitting;
    private bool isSearchingProducts;
    private bool showOperationalContextModal;
    private bool isCreatingClienteExtension;
    private string? errorMessage;
    private string? statusMessage;
    private string? posInfoModalTitle;
    private string? posInfoModalMessage;
    private bool showPosInfoModal;
    private bool isCajaLoading;
    private bool cajaStateUnavailable;
    private bool hasCajaActiva;
    private bool hasCajaVencida;
    private bool cajaEnArqueo;
    private CajaSesionResponse? cajaActiva;
    private bool showCajaRequiredModal;
    private bool canEditServicePrice;
    private bool isOnline = true;
    private bool isSyncingOfflineQueue;
    private readonly List<VentaOfflineQueueDto> pendingOfflineSales = [];
    private bool isLoadingProforma;
    private bool isFromProforma;
    private bool canConvertProformas;
    private Guid? proformaId;
    private string? proformaSecuencial;
    private decimal saldoFavorDisponible;
    private decimal saldoFavorAplicado;
    private bool isResolvingPrices;

    [Parameter]
    [SupplyParameterFromQuery(Name = "proformaId")]
    public Guid? ProformaId { get; set; }
    private bool showWhatsAppModal;
    private bool showPagoQrModal;
    private bool showSupervisorPinModal;
    private AutorizarAccionRequest? highDiscountAuthorization;
    private FacturaEmissionResponse? lastFactura;
    private decimal lastFacturaTotal;
    private DotNetObjectReference<FacturacionPos>? dotNetReference;
    private IJSObjectReference? networkHandlerReference;
    private ElementReference productSearchInput;
    private ElementReference paymentAmountInput;
    private ElementReference checkoutButton;
    private ElementReference liquidationPanel;
    private bool showCombinedPayments;
    private int invoiceWorkspaceVersion;
    private decimal PaymentPending => Math.Max(0m, MontoPorCobrar - pagos.Sum(item => item.Monto));
    private const int SearchPageSize = 8;
    private int clienteSkip;
    private int productoSkip;
    private int clienteTotalCount;
    private int productoTotalCount;
    private bool CanGoPreviousClientes => clienteSkip > 0;
    private bool CanGoNextClientes => clienteSkip + SearchPageSize < clienteTotalCount;
    private bool CanGoPreviousProductos => productoSkip > 0;
    private bool CanGoNextProductos => productoSkip + SearchPageSize < productoTotalCount;
    private bool HasOperationalContext => selectedPuntoEmision is not null;
    private bool CanOperatePos => HasOperationalContext && hasCajaActiva && !hasCajaVencida && !cajaEnArqueo;
    private bool CanOperateSearch => HasOperationalContext && !hasCajaVencida && !cajaEnArqueo && (hasCajaActiva || !isOnline);
    private bool IsCashPayment => pagos.Any(payment => !payment.EsCredito && SriCatalogCodes.NormalizeFormaPagoCode(payment.FormaPago) == SriCatalogCodes.FormaPagoEfectivo);
    private decimal MontoPorCobrar => Math.Max(0m, GetCartTotal() - saldoFavorAplicado);
    private decimal MontoEfectivoAplicado => pagos.Where(payment => !payment.EsCredito && SriCatalogCodes.NormalizeFormaPagoCode(payment.FormaPago) == SriCatalogCodes.FormaPagoEfectivo).Sum(payment => payment.Monto);
    private decimal TotalPagosAplicados => pagos.Sum(payment => payment.Monto) + saldoFavorAplicado;
    private decimal VueltoCalculado => Math.Max(0m, Math.Round((efectivoRecibido ?? 0m) - MontoEfectivoAplicado, 2, MidpointRounding.AwayFromZero));
    private decimal MontoPendienteEfectivo => IsCashPayment ? Math.Max(0m, Math.Round(MontoEfectivoAplicado - (efectivoRecibido ?? 0m), 2, MidpointRounding.AwayFromZero)) : 0m;
    private bool IsCashPaymentCovered => !IsCashPayment || MontoEfectivoAplicado <= 0 || (efectivoRecibido ?? 0m) >= MontoEfectivoAplicado;
    private string CajaModalTitle => cajaEnArqueo ? "Caja en proceso de arqueo" : hasCajaVencida ? "Caja pendiente de cierre" : "Caja cerrada";
    private string CajaModalMessage => cajaEnArqueo
        ? "La caja de este usuario está en proceso de arqueo y no puede usarse para facturar hasta que finalice el cierre."
        : hasCajaVencida && cajaActiva is not null
            ? $"Tienes una caja abierta desde {cajaActiva.FechaApertura.ToLocalTime():dd/MM/yyyy HH:mm}. Debes cerrarla antes de operar el POS y abrir una nueva caja con la fecha correcta de hoy."
            : "No tienes una caja abierta para operar el POS. Debes abrir la caja antes de buscar clientes, cargar productos o facturar.";
    private string CajaModalActionText => cajaEnArqueo || hasCajaVencida ? "Ir a cerrar caja" : "Ir a abrir caja";
    private string LastFacturaRideLink => lastFactura is null ? string.Empty : $"api/reporteria/facturas/{lastFactura.FacturaId}/ride";
    private string LastFacturaXmlLink => lastFactura is null ? string.Empty : $"api/reporteria/facturas/{lastFactura.FacturaId}/xml-generado";

    protected override async Task OnInitializedAsync()
    {
        await ResolveCurrentUserCapabilitiesAsync();
        await LoadCatalogosAsync();
        await LoadPuntosEmisionAsync();
        await LoadOperadoresAsync();
        await LoadCajaStateAsync();
        await InitializeOfflineModeAsync();
        await RefreshOfflineQueueStateAsync();
        if (ProformaId.HasValue)
        {
            await LoadProformaIntoPosAsync(ProformaId.Value);
        }
    }

    private async Task LoadProformaIntoPosAsync(Guid id)
    {
        isLoadingProforma = true;
        errorMessage = null;
        statusMessage = null;
        try
        {
            var proforma = await ProformasApiClient.GetByIdAsync(id);
            if (proforma is null || proforma.Estado != 1 || proforma.FacturaId.HasValue)
            {
                ShowPosInfoModal("Proforma no disponible", "La proforma ya fue procesada o no está pendiente. Actualiza el listado antes de continuar.");
                return;
            }

            if (proforma.BodegaId == Guid.Empty || puntosEmision.All(point => point.BodegaId != proforma.BodegaId))
            {
                ShowPosInfoModal("Punto de emisión no disponible", "La empresa no tiene un punto de emisión habilitado para la bodega de esta proforma.");
                return;
            }

            var punto = puntosEmision
                .Where(point => point.BodegaId == proforma.BodegaId)
                .OrderByDescending(point => point.IsDefault)
                .First();
            selectedPuntoEmision = punto;
            showOperationalContextModal = false;

            selectedCliente = new PosClienteResponse
            {
                ClienteId = proforma.ClienteId,
                PersonaId = proforma.ClienteId,
                TipoIdentificacion = proforma.ClienteTipoIdentificacion,
                Identificacion = proforma.ClienteIdentificacion,
                NombreCompleto = proforma.ClienteNombre,
                Email = proforma.ClienteEmail,
                Telefono = proforma.ClienteTelefono,
                Direccion = proforma.ClienteDireccion,
                HasClienteExtension = true
            };
            if (isOnline && selectedCliente.ClienteId.HasValue)
            {
                try { saldoFavorDisponible = (await PricingApiClient.GetWalletAsync(selectedCliente.ClienteId.Value)).SaldoActual; }
                catch (HttpRequestException ex) { errorMessage = ex.Message; }
            }

            var preparedLines = new List<CartItemModel>();
            foreach (var detail in proforma.Detalles)
            {
                var term = string.IsNullOrWhiteSpace(detail.ProductoCodigo) ? detail.ProductoNombre : detail.ProductoCodigo;
                var page = await FacturacionApiClient.SearchProductosAsync(term, 0, 50, proforma.BodegaId);
                var product = page.Items.FirstOrDefault(item => item.ProductoId == detail.ProductoId);
                if (product is null)
                {
                    ShowPosInfoModal("Producto no disponible", $"No se encontró “{detail.ProductoNombre}” en la bodega de la proforma. Actualiza el inventario o revisa el producto antes de emitir.");
                    return;
                }

                preparedLines.Add(new CartItemModel
                {
                    RowId = Guid.NewGuid(),
                    ProductoId = detail.ProductoId,
                    Codigo = detail.ProductoCodigo,
                    Nombre = detail.ProductoNombre,
                    Cantidad = detail.Cantidad,
                    PrecioVenta = detail.PrecioUnitario,
                    Descuento = detail.Descuento,
                    PorcentajeIva = detail.TarifaIVA,
                    ControlaStock = detail.ControlaStock,
                    StockDisponible = product.StockActual,
                    UsuarioIdOperador = !detail.ControlaStock && administradorOperadorPredeterminado.HasValue &&
                        operadores.Any(operatorItem => operatorItem.UsuarioId == administradorOperadorPredeterminado.Value)
                            ? administradorOperadorPredeterminado : null
                });
            }

            cartItems.Clear();
            cartItems.AddRange(preparedLines);
            productoResults.Clear();
            productoSearchTerm = string.Empty;
            clienteSearchTerm = proforma.ClienteIdentificacion;
            observacion = proforma.Observacion;
            proformaId = proforma.Id;
            proformaSecuencial = proforma.Secuencial;
            isFromProforma = true;

            var efectivo = formasPago.FirstOrDefault(item => item.Codigo == "01");
            formaPago = efectivo?.Codigo ?? formasPago.FirstOrDefault()?.Codigo ?? "01";
            pagos.Clear();
            pagos.Add(new EmitirFacturaPagoRequest { FormaPago = formaPago, Monto = proforma.Total });
            efectivoRecibido = formaPago == "01" ? proforma.Total : null;
            statusMessage = $"Proforma {proforma.Secuencial} cargada. Revisa la forma de pago y pulsa “Emitir factura” para confirmar.";
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException)
        {
            ShowPosInfoModal("No se pudo cargar la proforma", exception.Message);
        }
        finally
        {
            isLoadingProforma = false;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && !showCajaRequiredModal && !showOperationalContextModal && CanOperateSearch)
        {
            await FocusProductSearchAsync();
        }
    }

    private async Task FocusProductSearchAsync()
    {
        await productSearchInput.FocusAsync(preventScroll: true);
    }

    private async Task FocusPaymentAsync()
    {
        await liquidationPanel.FocusAsync();
    }

    private async Task HandlePosKeyDownAsync(KeyboardEventArgs args)
    {
        switch (args.Key)
        {
            case "F2":
                if (!IsPosModalOpen && CanOperateSearch)
                {
                    await FocusProductSearchAsync();
                }
                break;
            case "F4":
                if (!IsPosModalOpen && CanOperatePos && cartItems.Count > 0)
                {
                    await FocusPaymentAsync();
                }
                break;
            case "Escape":
                CloseTopmostModalOrClearSearch();
                break;
        }
    }

    private async Task HandlePaymentKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key == "Enter" && !isSubmitting)
        {
            await CobrarAsync();
        }
    }

    private bool showDocumentPreview, showCancelDraft;
    private bool IsPosModalOpen => showCajaRequiredModal || showOperationalContextModal || showPosInfoModal || showWhatsAppModal || showPagoQrModal || showSupervisorPinModal || showDocumentPreview || showCancelDraft || showCombinedPayments;

    private void RequestNewInvoice()
    {
        if (isSubmitting) return;
        if (cartItems.Count > 0) showCancelDraft = true;
        else StartNewInvoice();
    }

    private void StartNewInvoice()
    {
        if (isSubmitting) return;
        ResetInvoiceWorkspace();
        statusMessage = "Nueva factura lista.";
    }

    private void ResetInvoiceWorkspace()
    {
        invoiceWorkspaceVersion++;
        cartItems.Clear();
        pagos.Clear();
        pagos.Add(new EmitirFacturaPagoRequest { FormaPago = formaPago });
        selectedCliente = null;
        clienteSearchTerm = productoSearchTerm = string.Empty;
        clienteResults.Clear();
        productoResults.Clear();
        clienteSkip = productoSkip = clienteTotalCount = productoTotalCount = 0;
        showCombinedPayments = showDocumentPreview = showSupervisorPinModal = false;
        saldoFavorAplicado = saldoFavorDisponible = 0m;
        efectivoRecibido = null;
        observacion = null;
        highDiscountAuthorization = null;
        lastFactura = null;
        lastFacturaTotal = 0m;
        proformaId = null;
        proformaSecuencial = null;
        isFromProforma = false;
        showCancelDraft = false;
        errorMessage = null;
        if (ProformaId.HasValue)
        {
            ProformaId = null;
            NavigationManager.NavigateTo("/facturacion/pos", replace: true);
        }
    }

    private void CancelCurrentDraft()
    {
        if (isSubmitting || isFromProforma) return;
        cartItems.Clear();
        pagos.Clear();
        pagos.Add(new EmitirFacturaPagoRequest { FormaPago = formaPago });
        saldoFavorAplicado = 0;
        efectivoRecibido = null;
        observacion = null;
        highDiscountAuthorization = null;
        showCancelDraft = false;
        statusMessage = "Se canceló la edición. No se emitió ni anuló ningún comprobante.";
    }

    private void CloseTopmostModalOrClearSearch()
    {
        if (showCombinedPayments) showCombinedPayments = false;
        else if (showDocumentPreview) showDocumentPreview = false;
        else if (showCancelDraft) showCancelDraft = false;
        else if (showPagoQrModal) ClosePagoQrModal();
        else if (showWhatsAppModal) CloseWhatsAppModal();
        else if (showPosInfoModal) ClosePosInfoModal();
        else if (showOperationalContextModal) showOperationalContextModal = false;
        else if (showCajaRequiredModal) showCajaRequiredModal = false;
        else
        {
            productoSearchTerm = string.Empty;
            productoResults.Clear();
            productoTotalCount = 0;
        }
    }

    private async Task ResolveCurrentUserCapabilitiesAsync()
    {
        if (AuthenticationStateTask is null)
        {
            canEditServicePrice = false;
            return;
        }

        var authenticationState = await AuthenticationStateTask;
        var user = authenticationState.User;
        canConvertProformas = SecurityAuthorizationRules.HasAnyPermissionForClient(user, [SecurityPermissions.ProformasConvertir]);
        canEditServicePrice = user.Identity?.IsAuthenticated == true &&
            (user.IsInRole(SecurityRoleNames.SuperAdministrador) ||
             user.IsInRole(SecurityRoleNames.Administrador) ||
             user.IsInRole(SecurityRoleNames.AdministradorSistema) ||
             user.IsInRole(SecurityRoleNames.AdministradorEmpresa));
        administradorOperadorPredeterminado = canEditServicePrice &&
            Guid.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) ? userId : null;
    }

    private async Task LoadCatalogosAsync()
    {
        formasPago.Clear();
        formasPago.AddRange(await CatalogosApiClient.GetItemsAsync("FORMA_PAGO_SRI", true));
        formaPago = formasPago.FirstOrDefault()?.Codigo ?? "01";
        pagos[0].FormaPago = formaPago;
    }

    private async Task LoadPuntosEmisionAsync()
    {
        puntosEmision.Clear();
        puntosEmision.AddRange(await FacturacionApiClient.GetPuntosEmisionAsync());

        if (puntosEmision.Count == 0)
        {
            errorMessage = "La empresa activa no tiene puntos de emision configurados. Debes parametrizarlos antes de facturar.";
            statusMessage = null;
            showOperationalContextModal = false;
            selectedPuntoEmision = null;
            return;
        }

        selectedPuntoEmision ??= puntosEmision.FirstOrDefault(current => current.IsDefault) ?? puntosEmision[0];
        showOperationalContextModal = hasCajaActiva && !hasCajaVencida && !cajaEnArqueo && !cajaStateUnavailable;
    }

    private async Task LoadOperadoresAsync()
    {
        operadores.Clear();
        operadoresErrorMessage = null;

        try
        {
            operadores.AddRange(await GetReadOnlyDataWithAutomaticRetriesAsync(FacturacionApiClient.GetOperadoresAsync));
        }
        catch (HttpRequestException)
        {
            operadoresErrorMessage = "No se pudo cargar la lista de operadores después de los reintentos automáticos. No se permitirá facturar servicios sin validar el operador.";
        }
    }

    private static async Task<IReadOnlyCollection<T>> GetReadOnlyDataWithAutomaticRetriesAsync<T>(Func<Task<IReadOnlyCollection<T>>> load)
    {
        const int maxAttempts = 3;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await load();
            }
            catch (HttpRequestException exception) when ((exception.StatusCode is null || (int)exception.StatusCode.Value >= 500) && attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(300 * attempt));
            }
        }
    }

    private async Task LoadCajaStateAsync()
    {
        isCajaLoading = true;
        cajaStateUnavailable = false;

        try
        {
            var cajaConsultada = await GetCajaWithAutomaticRetriesAsync();
            if (cajaConsultada is not null &&
                (!await CajaBelongsToCurrentUserAndCompanyAsync(cajaConsultada) ||
                 cajaConsultada.EstadoCaja is not ("Abierta" or "EnArqueo")))
            {
                Logger.LogWarning(
                    "La API devolvió una sesión de caja que no coincide con el usuario o empresa activos del POS. CajaSesionId: {CajaSesionId}, EmpresaCaja: {EmpresaCajaId}, UsuarioCaja: {UsuarioCajaId}.",
                    cajaConsultada.Id,
                    cajaConsultada.EmpresaId,
                    cajaConsultada.UsuarioId);
                cajaActiva = null;
                hasCajaActiva = false;
                hasCajaVencida = false;
                cajaEnArqueo = false;
                cajaStateUnavailable = true;
                showCajaRequiredModal = false;
                showOperationalContextModal = false;
                return;
            }

            cajaActiva = cajaConsultada;
            cajaEnArqueo = cajaActiva?.EstadoCaja == "EnArqueo";
            hasCajaActiva = cajaActiva?.EstadoCaja == "Abierta";
            hasCajaVencida = hasCajaActiva && cajaActiva!.FechaApertura.ToLocalTime().Date < DateTime.Today;
            showCajaRequiredModal = !hasCajaActiva || hasCajaVencida;
            if (showCajaRequiredModal)
            {
                showOperationalContextModal = false;
                errorMessage = cajaEnArqueo
                    ? "La caja está en proceso de arqueo y no puede usarse para facturar."
                    : hasCajaVencida
                    ? "Tienes una caja abierta de un dia anterior. Cierra esa caja antes de volver a operar el POS."
                    : "Debes abrir una caja para este usuario antes de operar el POS.";
            }
        }
        catch (HttpRequestException)
        {
            hasCajaActiva = false;
            hasCajaVencida = false;
            cajaEnArqueo = false;
            cajaActiva = null;
            cajaStateUnavailable = true;
            showCajaRequiredModal = false;
            showOperationalContextModal = false;
            errorMessage = null;
        }
        finally
        {
            isCajaLoading = false;
        }
    }

    private async Task<bool> CajaBelongsToCurrentUserAndCompanyAsync(CajaSesionResponse caja)
    {
        var empresaActivaId = await GetActiveEmpresaIdAsync();
        if (empresaActivaId is null || caja.EmpresaId != empresaActivaId.Value || caja.UsuarioId == Guid.Empty || AuthenticationStateTask is null)
        {
            return false;
        }

        var authenticationState = await AuthenticationStateTask;
        return Guid.TryParse(authenticationState.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var usuarioActivoId)
            && usuarioActivoId != Guid.Empty
            && caja.UsuarioId == usuarioActivoId;
    }

    private async Task<CajaSesionResponse?> GetCajaWithAutomaticRetriesAsync()
    {
        const int maxAttempts = 3;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await CajaApiClient.GetActivaAsync();
            }
            catch (HttpRequestException exception) when ((exception.StatusCode is null || (int)exception.StatusCode.Value >= 500) && attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(300 * attempt));
            }
        }
    }

    private async Task SearchClientesAsync()
    {
        clienteSkip = 0;
        await LoadClientesPageAsync();
    }

    private async Task LoadClientesPageAsync()
    {
        var workspaceVersion = invoiceWorkspaceVersion;
        errorMessage = null;
        statusMessage = null;
        clienteResults.Clear();

        if (!EnsureOperationalContextForSearch())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(clienteSearchTerm) || clienteSearchTerm.Trim().Length < 2)
        {
            return;
        }

        if (!isOnline)
        {
            var empresaId = await GetActiveEmpresaIdAsync();
            if (empresaId is null)
            {
                errorMessage = "No se pudo identificar la empresa activa. Conéctate para validar la sesión antes de continuar.";
                return;
            }

            var normalizedTerm = clienteSearchTerm.Trim();
            var cachedClients = await JsRuntime.InvokeAsync<List<PosClienteResponse>>(
                "easyMarketPosOffline.getClientes", empresaId.Value.ToString());
            if (workspaceVersion != invoiceWorkspaceVersion) return;
            var matches = cachedClients.Where(current =>
                    current.Identificacion.Contains(normalizedTerm, StringComparison.OrdinalIgnoreCase) ||
                    current.NombreCompleto.Contains(normalizedTerm, StringComparison.OrdinalIgnoreCase) ||
                    (current.NombreComercial?.Contains(normalizedTerm, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToArray();
            clienteTotalCount = matches.Length;
            clienteResults.AddRange(matches.Skip(clienteSkip).Take(SearchPageSize));
            return;
        }

        var page = await FacturacionApiClient.SearchClientesAsync(clienteSearchTerm.Trim(), clienteSkip, SearchPageSize);
        if (workspaceVersion != invoiceWorkspaceVersion) return;
        clienteResults.AddRange(page.Items);
        clienteTotalCount = page.TotalCount;
    }

    private async Task SearchProductosAsync()
    {
        if (!CanOperateSearch || isSearchingProducts)
        {
            return;
        }

        productoSkip = 0;
        await LoadProductosPageAsync();
    }

    private Task SubmitProductSearchAsync()
    {
        return SearchProductosAsync();
    }

    private async Task LoadProductosPageAsync()
    {
        var workspaceVersion = invoiceWorkspaceVersion;
        errorMessage = null;
        statusMessage = null;
        productoResults.Clear();

        if (!EnsureOperationalContextForSearch())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(productoSearchTerm) || productoSearchTerm.Trim().Length < 2)
        {
            return;
        }

        isSearchingProducts = true;
        try
        {
            if (!isOnline)
            {
                var empresaId = await GetActiveEmpresaIdAsync();
                if (empresaId is null)
                {
                    errorMessage = "No se pudo identificar la empresa activa. No se usará una caché de otra empresa.";
                    return;
                }
                var cachedProducts = await JsRuntime.InvokeAsync<List<StockLocalCacheDto>>("easyMarketPosOffline.getCatalogo", empresaId.Value.ToString());
                if (workspaceVersion != invoiceWorkspaceVersion) return;
                var normalizedTerm = productoSearchTerm.Trim();
                var matchingProducts = cachedProducts
                    .Where(current =>
                        current.BodegaId == selectedPuntoEmision?.BodegaId &&
                        (current.CodigoBarra.Contains(normalizedTerm, StringComparison.OrdinalIgnoreCase) ||
                         current.Nombre.Contains(normalizedTerm, StringComparison.OrdinalIgnoreCase)))
                    .ToArray();

                productoTotalCount = matchingProducts.Length;
                productoResults.AddRange(matchingProducts
                    .Skip(productoSkip)
                    .Take(SearchPageSize)
                    .Select(current => new PosProductoResponse
                    {
                        ProductoId = current.ProductoId,
                        Codigo = current.CodigoBarra,
                        Nombre = current.Nombre,
                        PrecioVenta = current.Precio,
                        PorcentajeIva = current.TarifaIVA,
                        StockActual = current.StockDisponible,
                        ControlaStock = current.ControlaStock
                    }));
                return;
            }

            var page = await FacturacionApiClient.SearchProductosAsync(productoSearchTerm.Trim(), productoSkip, SearchPageSize, selectedPuntoEmision?.BodegaId);
            if (workspaceVersion != invoiceWorkspaceVersion) return;
            productoResults.AddRange(page.Items);
            productoTotalCount = page.TotalCount;
        }
        catch (HttpRequestException exception)
        {
            errorMessage = exception.Message;
            productoTotalCount = 0;
        }
        catch (JSException)
        {
            errorMessage = "No se pudo consultar el catálogo local. Actualiza la caché del POS cuando tengas conexión.";
            productoTotalCount = 0;
        }
        finally
        {
            isSearchingProducts = false;
        }
    }

    private async Task SelectCliente(PosClienteResponse cliente)
    {
        selectedCliente = cliente;
        clienteResults.Clear();
        clienteSearchTerm = cliente.Identificacion;
        saldoFavorAplicado = 0m;
        saldoFavorDisponible = 0m;
        if (isOnline && cliente.ClienteId.HasValue)
        {
            try
            {
                var wallet = await PricingApiClient.GetWalletAsync(cliente.ClienteId.Value);
                if (selectedCliente?.ClienteId == cliente.ClienteId) saldoFavorDisponible = wallet.SaldoActual;
            }
            catch (HttpRequestException ex) { errorMessage = ex.Message; }
        }
        await RecalculateCartPricesAsync();
    }

    private async Task PreviousClientesAsync()
    {
        if (!CanGoPreviousClientes)
        {
            return;
        }

        clienteSkip = Math.Max(0, clienteSkip - SearchPageSize);
        await LoadClientesPageAsync();
    }

    private async Task NextClientesAsync()
    {
        if (!CanGoNextClientes)
        {
            return;
        }

        clienteSkip += SearchPageSize;
        await LoadClientesPageAsync();
    }

    private async Task PreviousProductosAsync()
    {
        if (!CanGoPreviousProductos)
        {
            return;
        }

        productoSkip = Math.Max(0, productoSkip - SearchPageSize);
        await LoadProductosPageAsync();
    }

    private async Task NextProductosAsync()
    {
        if (!CanGoNextProductos)
        {
            return;
        }

        productoSkip += SearchPageSize;
        await LoadProductosPageAsync();
    }

    private async Task AddProducto(PosProductoResponse producto)
    {
        if (isFromProforma)
        {
            return;
        }
        errorMessage = null;
        statusMessage = null;

        if (!EnsureOperationalContext())
        {
            return;
        }

        if (producto.ControlaStock)
        {
            if (producto.StockActual <= 0)
            {
                errorMessage = $"{producto.Nombre} no tiene existencias en la bodega del punto de emisión.";
                return;
            }

            var existing = cartItems.FirstOrDefault(item => item.ProductoId == producto.ProductoId && item.ControlaStock);
            if (existing is not null)
            {
                if (existing.Cantidad + 1 > producto.StockActual)
                {
                    errorMessage = $"La cantidad de {producto.Nombre} no puede superar las {producto.StockActual:0.##} unidades disponibles en esta bodega.";
                    return;
                }

                existing.Cantidad += 1;
                statusMessage = $"Cantidad de {producto.Nombre} actualizada en la factura.";
                await RecalculateCartPricesAsync();
                return;
            }
        }

        cartItems.Add(new CartItemModel
        {
            RowId = Guid.NewGuid(),
            ProductoId = producto.ProductoId,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            PrecioVenta = producto.PrecioVenta,
            PrecioBase = producto.PrecioVenta,
            PorcentajeIva = producto.PorcentajeIva,
            ControlaStock = producto.ControlaStock,
            StockDisponible = producto.StockActual,
            UsuarioIdOperador = !producto.ControlaStock && administradorOperadorPredeterminado.HasValue &&
                operadores.Any(operador => operador.UsuarioId == administradorOperadorPredeterminado.Value)
                    ? administradorOperadorPredeterminado : null,
            Cantidad = 1
        });
        statusMessage = $"{producto.Nombre} agregado a la factura.";
        await RecalculateCartPricesAsync();
    }

    private void AddCashDenomination(decimal amount)
    {
        efectivoRecibido = Math.Round((efectivoRecibido ?? 0m) + amount, 2, MidpointRounding.AwayFromZero);
    }

    private async Task ConfigurePrinterAgentAsync()
    {
        var saved = await PosHardwareService.ConfigureAgentAsync();
        if (saved) await PopupNotificationService.ShowSuccessAsync("Preferencia de impresión guardada en este terminal.");
        else await PopupNotificationService.ShowErrorAsync("Usa una URL HTTP local de localhost o 127.0.0.1 para el agente ESC/POS.");
    }

    private void SetExactCash()
    {
        efectivoRecibido = MontoEfectivoAplicado;
    }

    private void ClearCash()
    {
        efectivoRecibido = null;
    }

    private void AddPaymentLine()
    {
        var code = formasPago.FirstOrDefault(item => !pagos.Any(payment => payment.FormaPago == item.Codigo))?.Codigo
            ?? formasPago.FirstOrDefault()?.Codigo ?? "01";
        pagos.Add(new EmitirFacturaPagoRequest { FormaPago = code, Monto = 0m });
    }

    private void RemovePaymentLine(EmitirFacturaPagoRequest payment)
    {
        if (pagos.Count > 1) pagos.Remove(payment);
    }

    private void SetCreditPayment(EmitirFacturaPagoRequest payment)
    {
        if (payment.EsCredito) payment.FormaPago = "20";
    }

    private decimal GetPaymentRemaining(EmitirFacturaPagoRequest payment) =>
        Math.Max(0m, Math.Round(MontoPorCobrar - pagos.Where(item => !ReferenceEquals(item, payment)).Sum(item => item.Monto), 2));

    private async Task IncrementQuantity(CartItemModel item)
    {
        if (isFromProforma) return;
        if (item.ControlaStock && item.Cantidad + 1 > item.StockDisponible)
        {
            errorMessage = $"Solo hay {item.StockDisponible:0.##} unidades disponibles de {item.Nombre} en esta bodega.";
            return;
        }

        item.Cantidad += 1;
        await RecalculateCartPricesAsync();
    }

    private async Task DecrementQuantity(CartItemModel item)
    {
        if (isFromProforma) return;
        if (item.Cantidad <= 1)
        {
            return;
        }

        item.Cantidad -= 1;
        await RecalculateCartPricesAsync();
    }

    private async Task RemoveProducto(Guid rowId)
    {
        if (isFromProforma) return;
        var existing = cartItems.FirstOrDefault(item => item.RowId == rowId);
        if (existing is not null)
        {
            cartItems.Remove(existing);
            await RecalculateCartPricesAsync();
        }
    }

    private async Task RecalculateCartPricesAsync()
    {
        if (pagos.Count == 1) pagos[0].Monto = MontoPorCobrar;
        if (!isOnline || selectedCliente?.ClienteId is not Guid clienteId || cartItems.Count == 0 || isFromProforma) return;
        isResolvingPrices = true;
        try
        {
            var resolved = await PricingApiClient.ResolveAsync(new PriceCartRequest
            {
                ClienteId = clienteId,
                Items = cartItems.GroupBy(x => x.ProductoId).Select(g => new PriceCartLineRequest { ProductoId = g.Key, Cantidad = g.Sum(x => x.Cantidad) }).ToList()
            });
            var byProduct = resolved.Items.ToDictionary(x => x.ProductoId);
            foreach (var productGroup in cartItems.GroupBy(x => x.ProductoId))
            {
                if (!byProduct.TryGetValue(productGroup.Key, out var price)) continue;
                var rows = productGroup.ToArray();
                var remainingDiscount = price.DescuentoPromocion;
                foreach (var row in rows)
                {
                    row.PrecioVenta = row.IsService && canEditServicePrice ? row.PrecioVenta : price.PrecioAplicado;
                    row.PrecioListaNombre = price.ListaPrecio;
                    row.DescuentoPromocion = rows[^1] == row ? remainingDiscount : Math.Round(price.DescuentoPromocion * row.Cantidad / price.Cantidad, 2, MidpointRounding.AwayFromZero);
                    remainingDiscount -= row.DescuentoPromocion;
                }
            }
            saldoFavorAplicado = Math.Min(saldoFavorAplicado, Math.Min(saldoFavorDisponible, GetCartTotal()));
            if (pagos.Count == 1) pagos[0].Monto = MontoPorCobrar;
        }
        catch (HttpRequestException ex) { errorMessage = ex.Message; }
        finally { isResolvingPrices = false; }
    }

    private async Task CobrarAsync()
    {
        if (isSubmitting)
        {
            return;
        }

        if (isFromProforma && !canConvertProformas)
        {
            ShowPosInfoModal("Acceso no permitido", "La conversión de proformas requiere el permiso de cajero.");
            return;
        }

        errorMessage = null;
        statusMessage = null;

        if (selectedCliente is null)
        {
            errorMessage = "Selecciona un cliente antes de cobrar.";
            ShowPosInfoModal("Datos pendientes", errorMessage);
            return;
        }

        if (!selectedCliente.HasClienteExtension || !selectedCliente.ClienteId.HasValue)
        {
            errorMessage = "La persona seleccionada aun no tiene el rol de cliente en esta empresa. Activalo antes de facturar.";
            ShowPosInfoModal("Cliente pendiente de activar", errorMessage);
            return;
        }

        if (!EnsureOperationalContext())
        {
            return;
        }

        if (cartItems.Count == 0)
        {
            errorMessage = "Agrega al menos un producto al carrito.";
            ShowPosInfoModal("Detalle pendiente", errorMessage);
            return;
        }

        if (!isOnline && isFromProforma)
        {
            errorMessage = "Una factura iniciada desde proforma requiere conexión para vincular ambos documentos de forma segura.";
            ShowPosInfoModal("Se requiere conexión", errorMessage);
            return;
        }

        if (!isOnline && (pagos.Count != 1 || saldoFavorAplicado > 0m || pagos[0].EsCredito))
        {
            errorMessage = "El modo contingencia admite un solo medio de pago; los cobros combinados o a crédito requieren conexión para guardarse con trazabilidad.";
            ShowPosInfoModal("Se requiere conexión", errorMessage);
            return;
        }

        if (cartItems.Any(item => item.Cantidad <= 0))
        {
            errorMessage = "Todas las cantidades deben ser mayores a cero.";
            ShowPosInfoModal("Revisa las cantidades", errorMessage);
            return;
        }

        if (cartItems.Any(item => item.IsService && (!item.UsuarioIdOperador.HasValue || item.UsuarioIdOperador.Value == Guid.Empty)))
        {
            errorMessage = "Cada servicio debe tener un operador asignado antes de cobrar.";
            ShowPosInfoModal("Operador pendiente", errorMessage);
            return;
        }

        if (cartItems.Any(item => item.IsService && item.PrecioVenta < 0))
        {
            errorMessage = "El precio de los servicios no puede ser negativo.";
            ShowPosInfoModal("Revisa el precio", errorMessage);
            return;
        }

        if (isOnline && Math.Abs(TotalPagosAplicados - GetCartTotal()) > 0.01m)
        {
            errorMessage = "La suma de los pagos y el saldo a favor debe cubrir exactamente el total de la factura.";
            ShowPosInfoModal("Revisa los medios de pago", errorMessage);
            return;
        }

        if (IsCashPayment && !IsCashPaymentCovered)
        {
            errorMessage = $"El efectivo recibido no cubre el total. Faltan {MontoPendienteEfectivo:0.00}.";
            ShowPosInfoModal("Efectivo insuficiente", errorMessage);
            return;
        }

        isSubmitting = true;
        statusMessage = isOnline
            ? "Registrando la factura. La firma y el envío al SRI continuarán en segundo plano."
            : "Guardando la venta localmente para sincronizarla cuando vuelva la conexión.";
        await InvokeAsync(StateHasChanged);

        try
        {
            if (!isOnline)
            {
                await SaveOfflineSaleAsync();
                return;
            }

            var result = await FacturacionApiClient.EmitirFacturaAsync(new EmitirFacturaRequest
            {
                ProformaId = proformaId,
                ClienteId = selectedCliente.ClienteId.Value,
                BodegaId = selectedPuntoEmision!.BodegaId,
                Establecimiento = selectedPuntoEmision!.Establecimiento,
                PuntoEmision = selectedPuntoEmision.PuntoEmision,
                FormaPago = pagos.FirstOrDefault()?.FormaPago ?? formaPago,
                Observacion = observacion,
                MontoRecibido = IsCashPayment ? efectivoRecibido : null,
                VueltoEntregado = IsCashPayment ? VueltoCalculado : null,
                SaldoFavorAplicado = saldoFavorAplicado,
                AutorizacionSupervisor = highDiscountAuthorization,
                Pagos = isOnline ? pagos.Select(payment => new EmitirFacturaPagoRequest
                {
                    FormaPago = payment.FormaPago, Monto = payment.Monto,
                    EsCredito = payment.EsCredito,
                    LoteNumero = payment.LoteNumero, VoucherNumero = payment.VoucherNumero,
                    BancoNombre = payment.BancoNombre, NumeroReferencia = payment.NumeroReferencia
                }).Concat(saldoFavorAplicado > 0m
                    ? new[] { new EmitirFacturaPagoRequest { FormaPago = "15", Monto = saldoFavorAplicado } }
                    : Array.Empty<EmitirFacturaPagoRequest>()).ToArray() : [],
                Items = cartItems.Select(item => new EmitirFacturaDetalleRequest
                {
                    ProductoId = item.ProductoId,
                    Cantidad = item.Cantidad,
                    Descuento = item.Descuento,
                    PrecioUnitarioOverride = item.IsService ? item.PrecioVenta : null,
                    UsuarioIdOperador = item.IsService ? item.UsuarioIdOperador : null
                }).ToArray()
            });

            if (!result.Succeeded)
            {
                if (result.ErrorMessage?.Contains("SUPERVISOR_PIN_REQUIRED", StringComparison.OrdinalIgnoreCase) == true)
                {
                    showSupervisorPinModal = true;
                    statusMessage = "Se requiere autorización de supervisor para continuar con este descuento.";
                    return;
                }
                ShowPosInfoModal(
                    "No se pudo emitir la factura",
                    result.ErrorMessage ?? "No se pudo registrar la factura.");
                return;
            }

            lastFacturaTotal = GetCartTotal();
            statusMessage = $"{result.Data?.NumeroComprobante} registrada en estado pendiente. La validacion SRI sigue en segundo plano.";
            highDiscountAuthorization = null;
            lastFactura = result.Data;
            try
            {
                var ticket = new EscPosTicketRequest
                {
                    NumeroDocumento = result.Data?.NumeroComprobante ?? string.Empty,
                    Fecha = DateTimeOffset.Now,
                    Cliente = selectedCliente.NombreCompleto,
                    Total = lastFacturaTotal,
                    EfectivoRecibido = efectivoRecibido ?? 0m,
                    Vuelto = VueltoCalculado,
                    Lineas = cartItems.Select(item => new EscPosTicketLine
                    {
                        Descripcion = item.Nombre, Cantidad = item.Cantidad, Total = item.Total
                    }).ToArray(),
                    Pagos = pagos.Select(payment => new EscPosPaymentLine
                    {
                        MedioPago = payment.EsCredito ? "Crédito" : formasPago.FirstOrDefault(item => item.Codigo == payment.FormaPago)?.Nombre ?? payment.FormaPago,
                        Monto = payment.Monto, Referencia = payment.NumeroReferencia
                    }).Concat(saldoFavorAplicado > 0m ? new[] { new EscPosPaymentLine { MedioPago = "Saldo a favor", Monto = saldoFavorAplicado } } : Array.Empty<EscPosPaymentLine>()).ToArray()
                };
                // La factura ya está registrada. Limpiar antes de cualquier operación de hardware
                // evita que un fallo de impresión deje el documento listo para emitirse otra vez.
                ResetInvoiceWorkspace();
                await InvokeAsync(StateHasChanged);
                await PosHardwareService.PrintTicketAsync(ticket);
            }
            catch (JSException)
            {
                await PopupNotificationService.ShowInfoAsync("Factura emitida; puedes imprimir el ticket desde el navegador.");
            }
            await PopupNotificationService.ShowSuccessAsync(statusMessage);
            statusMessage = null;
            await LoadCajaStateAsync();
        }
        catch (HttpRequestException)
        {
            statusMessage = "No se pudo confirmar la respuesta del servidor. Revisa el monitor de facturas antes de reintentar para evitar duplicados. No se guardó una segunda venta offline.";
            ShowPosInfoModal("Emisión sin confirmar", statusMessage);
        }
        finally
        {
            isSubmitting = false;
        }
    }

    private async Task ActivarClienteExtensionAsync()
    {
        errorMessage = null;
        statusMessage = null;

        if (selectedCliente is null)
        {
            errorMessage = "Selecciona una persona antes de crear la extension de cliente.";
            return;
        }

        isCreatingClienteExtension = true;

        try
        {
            var request = new ClienteRequest
            {
                TipoIdentificacion = selectedCliente.TipoIdentificacion,
                Identificacion = selectedCliente.Identificacion,
                RazonSocialONombresCompletos = selectedCliente.NombreCompleto,
                NombreComercial = selectedCliente.NombreComercial,
                DireccionPrincipal = string.IsNullOrWhiteSpace(selectedCliente.Direccion) ? "Sin direccion registrada" : selectedCliente.Direccion,
                CorreoElectronicoPrincipal = selectedCliente.Email,
                CorreoFacturacionElectronica = selectedCliente.Email,
                TelefonoCelular = selectedCliente.Telefono,
                TipoCliente = selectedCliente.TipoIdentificacion == "04" ? "Juridico" : "Natural",
                EstadoCredito = "Normal",
                IsActive = true
            };

            var result = await ClientesApiClient.CreateAsync(request);
            if (!result.Succeeded)
            {
                errorMessage = result.ErrorMessage ?? "No se pudo crear la extension comercial del cliente.";
                return;
            }

            statusMessage = "La persona ahora quedo habilitada como cliente para la empresa activa.";
            await PopupNotificationService.ShowSuccessAsync(statusMessage);
            clienteSearchTerm = selectedCliente.Identificacion;
            await SearchClientesAsync();

            var refreshed = clienteResults.FirstOrDefault(current => current.PersonaId == selectedCliente.PersonaId);
            if (refreshed is not null)
            {
                await SelectCliente(refreshed);
            }
        }
        catch (HttpRequestException)
        {
            errorMessage = "No se pudo activar la extension de cliente.";
            await PopupNotificationService.ShowErrorAsync(errorMessage);
        }
        finally
        {
            isCreatingClienteExtension = false;
        }
    }

    private decimal GetCartSubtotal() => cartItems.Sum(item => item.Subtotal);

    private decimal GetCartIva() => cartItems.Sum(item => item.IvaValor);

    private decimal GetCartSubtotalByRate(decimal rate)
        => cartItems.Where(item => item.PorcentajeIva == rate).Sum(item => item.Subtotal);

    private decimal GetCartIvaByRate(decimal rate)
        => cartItems.Where(item => item.PorcentajeIva == rate).Sum(item => item.IvaValor);

    private decimal GetCartPromotionSavings() => cartItems.Sum(item => item.DescuentoPromocion);

    private decimal GetCartTotal() => cartItems.Sum(item => item.Total);

    private void OpenLastFacturaWhatsApp()
    {
        if (lastFactura is null)
        {
            return;
        }

        showWhatsAppModal = true;
    }

    private void CloseWhatsAppModal()
    {
        showWhatsAppModal = false;
    }

    private void OpenPagoQrModal()
    {
        showPagoQrModal = true;
    }

    private void ClosePagoQrModal()
    {
        showPagoQrModal = false;
    }

    private async Task AuthorizeHighDiscountAsync(AutorizarAccionRequest authorization)
    {
        highDiscountAuthorization = authorization;
        showSupervisorPinModal = false;
        await CobrarAsync();
    }

    private void CloseSupervisorPinModal()
    {
        showSupervisorPinModal = false;
        highDiscountAuthorization = null;
    }

    private async Task OnPagoDigitalAprobadoAsync(string transactionId)
    {
        formaPago = "19";
        pagos.Clear();
        pagos.Add(new EmitirFacturaPagoRequest { FormaPago = formaPago, Monto = GetCartTotal() });
        efectivoRecibido = null;
        saldoFavorAplicado = 0m;
        showPagoQrModal = false;
        await PopupNotificationService.ShowSuccessAsync($"Pago digital confirmado: {transactionId}.");
    }

    public void Dispose()
    {
        dotNetReference?.Dispose();
    }

    private void OpenOperationalContextModal()
    {
        if (cajaStateUnavailable)
        {
            errorMessage = "No se pudo verificar la caja; el servidor no confirmó que esté abierta ni cerrada.";
            return;
        }

        if (!hasCajaActiva || hasCajaVencida)
        {
            showCajaRequiredModal = true;
            showOperationalContextModal = false;
            return;
        }

        showOperationalContextModal = true;
        errorMessage = null;
        statusMessage = null;
    }

    private async Task CloseOperationalContextModal()
    {
        if (!HasOperationalContext)
        {
            return;
        }

        errorMessage = null;
        statusMessage = null;
        showOperationalContextModal = false;
        if (CanOperateSearch)
        {
            await FocusProductSearchAsync();
        }
    }

    private void SelectPuntoEmision(PosPuntoEmisionResponse punto)
    {
        selectedPuntoEmision = punto;
    }

    private bool EnsureOperationalContext()
    {
        if (cajaStateUnavailable)
        {
            errorMessage = "No se pudo verificar la caja; el servidor no confirmó que esté abierta ni cerrada.";
            return false;
        }

        if (HasOperationalContext && hasCajaActiva && !hasCajaVencida && !cajaEnArqueo)
        {
            return true;
        }

        errorMessage = puntosEmision.Count == 0
            ? "La empresa activa no tiene puntos de emision configurados."
            : cajaEnArqueo
                ? "La caja está en proceso de arqueo y debe finalizarse antes de facturar."
                : hasCajaVencida
                ? "Tienes una caja abierta de un dia anterior. Debes cerrarla antes de operar el POS."
                : !hasCajaActiva
                ? "Debes abrir una caja para este usuario antes de operar el POS."
                : "Debes seleccionar un establecimiento y punto de emision antes de operar el POS.";
        showCajaRequiredModal = !hasCajaActiva || hasCajaVencida || cajaEnArqueo;
        showOperationalContextModal = !showCajaRequiredModal && puntosEmision.Count > 0;
        return false;
    }

    private bool EnsureOperationalContextForSearch()
    {
        if (HasOperationalContext && !hasCajaVencida && !cajaEnArqueo && (hasCajaActiva || !isOnline))
        {
            return true;
        }

        return EnsureOperationalContext();
    }

    private void GoToControlCaja()
    {
        NavigationManager.NavigateTo("/caja/control");
    }

    private void CloseCajaRequiredModal()
    {
        if (!hasCajaActiva || hasCajaVencida)
        {
            GoToControlCaja();
            return;
        }

        showCajaRequiredModal = false;
    }

    private void ShowPosInfoModal(string title, string message)
    {
        posInfoModalTitle = title;
        posInfoModalMessage = message;
        showPosInfoModal = true;
        errorMessage = null;
    }

    private void ClosePosInfoModal()
    {
        showPosInfoModal = false;
        posInfoModalTitle = null;
        posInfoModalMessage = null;
    }

    private async Task InitializeOfflineModeAsync()
    {
        try
        {
            isOnline = await JsRuntime.InvokeAsync<bool>("easyMarketPosOffline.isOnline");
            dotNetReference = DotNetObjectReference.Create(this);
            networkHandlerReference = await JsRuntime.InvokeAsync<IJSObjectReference>("easyMarketPosOffline.registerNetworkHandlers", dotNetReference);
            if (isOnline && selectedPuntoEmision is not null)
            {
                await RefreshOfflineCatalogAsync();
                await SyncOfflineQueueAsync();
            }
        }
        catch (JSException)
        {
            isOnline = true;
        }
        catch (HttpRequestException)
        {
            // Un fallo al actualizar la caché no debe impedir que el POS cargue.
            isOnline = true;
            statusMessage = "No se pudo actualizar la caché offline. Se conservaron las ventas locales pendientes.";
        }
        catch (InvalidOperationException exception)
        {
            isOnline = true;
            statusMessage = exception.Message;
        }
    }

    [JSInvokable]
    public async Task OnBrowserOnline()
    {
        isOnline = true;
        await PopupNotificationService.ShowInfoAsync("Conexión recuperada. Actualizando catálogo y sincronizando ventas pendientes...");
        try
        {
            await RefreshOfflineCatalogAsync();
        }
        catch (HttpRequestException)
        {
            statusMessage = "Se recuperó la conexión, pero no se pudo actualizar el catálogo. Se intentará sincronizar la cola guardada.";
        }
        catch (InvalidOperationException exception)
        {
            statusMessage = exception.Message;
        }
        if (selectedCliente?.ClienteId is Guid clienteId)
        {
            try { saldoFavorDisponible = (await PricingApiClient.GetWalletAsync(clienteId)).SaldoActual; }
            catch (HttpRequestException ex) { errorMessage = ex.Message; }
        }
        await RecalculateCartPricesAsync();
        await SyncOfflineQueueAsync();
        await RefreshOfflineQueueStateAsync();
        await InvokeAsync(StateHasChanged);
    }

    [JSInvokable]
    public async Task OnBrowserOffline()
    {
        isOnline = false;
        saldoFavorAplicado = 0m;
        foreach (var item in cartItems)
        {
            item.PrecioVenta = item.PrecioBase;
            item.DescuentoPromocion = 0m;
            item.PrecioListaNombre = null;
        }
        await PopupNotificationService.ShowInfoAsync("Modo contingencia activo. Listas, promociones y saldo a favor requieren conexión; se limpiaron del carrito para no mostrar importes sin validar.");
        await InvokeAsync(StateHasChanged);
    }

    private async Task RefreshOfflineCatalogAsync()
    {
        if (selectedPuntoEmision is null)
        {
            return;
        }

        var catalog = await PosOfflineApiClient.GetCatalogoCacheAsync(selectedPuntoEmision.BodegaId);
        var empresaId = await GetActiveEmpresaIdAsync();
        if (empresaId is null || empresaId == Guid.Empty)
        {
            throw new InvalidOperationException("No se pudo guardar el catálogo offline porque falta la empresa activa.");
        }
        if (catalog.EmpresaId != empresaId.Value)
        {
            throw new InvalidOperationException("La sesión seleccionada no coincide con la empresa autenticada; no se mezclará la caché offline.");
        }
        await JsRuntime.InvokeVoidAsync("easyMarketPosOffline.saveCatalogo", catalog, catalog.EmpresaId.ToString());
    }

    private async Task SaveOfflineSaleAsync()
    {
        if (selectedCliente?.ClienteId.HasValue != true || selectedPuntoEmision is null)
        {
            errorMessage = "No se pudo guardar en contingencia: cliente o punto de emision incompleto.";
            await PopupNotificationService.ShowErrorAsync(errorMessage);
            return;
        }

        var clienteId = selectedCliente.ClienteId.GetValueOrDefault();
        var empresaId = await GetActiveEmpresaIdAsync();
        if (empresaId is null || empresaId == Guid.Empty)
        {
            errorMessage = "No se guardó la venta: la sesión no tiene una empresa activa válida. Conéctate y vuelve a iniciar sesión.";
            await PopupNotificationService.ShowErrorAsync(errorMessage);
            return;
        }

        var offlineSale = new VentaOfflineQueueDto
        {
            EmpresaId = empresaId.Value,
            ClienteId = clienteId,
            BodegaId = selectedPuntoEmision.BodegaId,
            Establecimiento = selectedPuntoEmision.Establecimiento,
            PuntoEmision = selectedPuntoEmision.PuntoEmision,
            FormaPago = pagos.FirstOrDefault()?.FormaPago ?? formaPago,
            MontoRecibido = IsCashPayment ? efectivoRecibido : null,
            VueltoEntregado = IsCashPayment ? VueltoCalculado : null,
            TotalEstimado = GetCartTotal(),
            Observacion = observacion,
            FechaHoraLocal = DateTimeOffset.Now,
            FirmaPreliminarLocal = $"CONT-{DateTimeOffset.Now:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..30],
            Items = cartItems.Select(item => new VentaOfflineDetalleDto
            {
                ProductoId = item.ProductoId,
                Codigo = item.Codigo,
                Nombre = item.Nombre,
                Cantidad = item.Cantidad,
                PrecioUnitario = item.PrecioVenta,
                Descuento = item.Descuento,
                TarifaIVA = item.PorcentajeIva,
                UsuarioIdOperador = item.UsuarioIdOperador
            }).ToArray()
        };

        await JsRuntime.InvokeVoidAsync("easyMarketPosOffline.enqueueVenta", offlineSale);
        await RefreshOfflineQueueStateAsync();
        statusMessage = "Venta guardada localmente. Se sincronizara al recuperar internet.";
        await PopupNotificationService.ShowSuccessAsync(statusMessage);
        cartItems.Clear();
        productoResults.Clear();
        observacion = null;
        efectivoRecibido = null;
    }

    private async Task SyncOfflineQueueAsync()
    {
        if (isSyncingOfflineQueue)
        {
            return;
        }

        isSyncingOfflineQueue = true;
        try
        {
            var ventas = await GetPendingSalesForActiveCompanyAsync();
            if (ventas.Count == 0)
            {
                return;
            }

            var result = await PosOfflineApiClient.SincronizarAsync(ventas);
            var resolvedQueueIds = new HashSet<Guid>();
            foreach (var item in result.Resultados)
            {
                resolvedQueueIds.Add(item.LocalQueueId);
                if (item.Succeeded && item.FacturaId.HasValue && item.FacturaId.Value != Guid.Empty)
                {
                    await JsRuntime.InvokeVoidAsync("easyMarketPosOffline.removeVenta", item.LocalQueueId);
                    statusMessage = $"{item.NumeroComprobante ?? "Factura"} registrada. Estado del documento: {item.Estado}. {item.Mensaje}";
                }
                else
                {
                    var state = string.IsNullOrWhiteSpace(item.Estado) ? "Requiere revisión" : item.Estado;
                    var message = item.Mensaje ?? "El servidor no confirmó la factura; se conserva localmente para revisión y reintento.";
                    await JsRuntime.InvokeVoidAsync("easyMarketPosOffline.updateVentaState", item.LocalQueueId, state, message);
                }
            }

            foreach (var sale in ventas.Where(current => !resolvedQueueIds.Contains(current.LocalQueueId)))
            {
                await JsRuntime.InvokeVoidAsync("easyMarketPosOffline.updateVentaState", sale.LocalQueueId,
                    "Sin confirmación del servidor", "El servidor no devolvió resultado para esta venta. Se conserva localmente para revisión y reintento.");
            }

            await RefreshOfflineQueueStateAsync();
            await PopupNotificationService.ShowInfoAsync($"Sincronización: {result.Procesadas} confirmadas; {pendingOfflineSales.Count} venta(s) siguen pendientes o requieren revisión.");
        }
        catch (Exception exception) when (exception is HttpRequestException or JSException)
        {
            try
            {
                var pending = await GetPendingSalesForActiveCompanyAsync();
                foreach (var sale in pending)
                {
                    await JsRuntime.InvokeVoidAsync("easyMarketPosOffline.updateVentaState", sale.LocalQueueId,
                        "Pendiente de reintento", "No se recibió confirmación del servidor. La venta permanece guardada en este dispositivo.");
                }
                await RefreshOfflineQueueStateAsync();
            }
            catch (JSException)
            {
                // Si IndexedDB falla, no se intenta borrar ninguna venta; la cola permanece intacta.
            }
            await PopupNotificationService.ShowInfoAsync("La cola offline queda pendiente para el proximo intento.");
        }
        finally
        {
            isSyncingOfflineQueue = false;
        }
    }

    private async Task<Guid?> GetActiveEmpresaIdAsync()
    {
        var rawEmpresaId = await EmpresaSessionService.GetEmpresaIdAsync();
        return Guid.TryParse(rawEmpresaId, out var empresaId) && empresaId != Guid.Empty ? empresaId : null;
    }

    private async Task<List<VentaOfflineQueueDto>> GetPendingSalesForActiveCompanyAsync()
    {
        var empresaId = await GetActiveEmpresaIdAsync();
        if (!empresaId.HasValue) return [];
        var queued = await JsRuntime.InvokeAsync<List<VentaOfflineQueueDto>>(
            "easyMarketPosOffline.getVentasPendientes", empresaId.Value.ToString());
        return queued.Where(sale => sale.EmpresaId == empresaId.Value).ToList();
    }

    private async Task RefreshOfflineQueueStateAsync()
    {
        try
        {
            pendingOfflineSales.Clear();
            var queued = await GetPendingSalesForActiveCompanyAsync();
            pendingOfflineSales.AddRange(queued);
        }
        catch (JSException)
        {
            // IndexedDB todavía puede no estar disponible durante el primer render del navegador.
        }
    }

    private sealed class CartItemModel
    {
        public Guid RowId { get; set; }

        public Guid ProductoId { get; set; }

        public Guid? UsuarioIdOperador { get; set; }

        public string Codigo { get; set; } = string.Empty;

        public string Nombre { get; set; } = string.Empty;

        public decimal Cantidad { get; set; } = 1;

        public decimal PrecioVenta { get; set; }
        public decimal PrecioBase { get; set; }

        public decimal Descuento { get; set; }
        public decimal DescuentoPromocion { get; set; }
        public string? PrecioListaNombre { get; set; }

        public decimal PorcentajeIva { get; set; }

        public bool ControlaStock { get; set; }

        public decimal StockDisponible { get; set; }

        public bool IsService => !ControlaStock;

        public decimal Subtotal => Math.Max(0m, Math.Round(Cantidad * PrecioVenta - Descuento - DescuentoPromocion, 2));

        public decimal IvaValor => Math.Round(Subtotal * (PorcentajeIva / 100m), 2);

        public decimal Total => Subtotal + IvaValor;
    }
}

