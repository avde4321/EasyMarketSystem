using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Authorization;
using TestDeIa.Client.Services.Catalogos;
using TestDeIa.Client.Services.Empresa;
using TestDeIa.Client.Services.Inventario;
using TestDeIa.Shared.Requests.Empresa;
using TestDeIa.Shared.Responses.Catalogos;
using TestDeIa.Shared.Responses.Inventario;
using TestDeIa.Shared.Sri;

namespace TestDeIa.Client.Pages;

public partial class Empresa
{
    [Inject]
    private EmpresaApiClient EmpresaApiClient { get; set; } = default!;
    [Inject] private EmpresaSessionService EmpresaSessionService { get; set; } = default!;
    [Inject] private AuthenticationStateProvider AuthenticationStateProvider { get; set; } = default!;
    [Inject] private NavigationManager NavigationManager { get; set; } = default!;
    [Inject] private TestDeIa.Client.Services.Saas.SaasApiClient SaasApiClient { get; set; } = default!;
    private IReadOnlyCollection<TestDeIa.Shared.Responses.Saas.SaasPlanResponse> planesIniciales = [];

    [Inject]
    private CatalogosApiClient CatalogosApiClient { get; set; } = default!;

    [Inject]
    private InventarioApiClient InventarioApiClient { get; set; } = default!;

    private static readonly string[] WorkflowSteps = ["Datos generales", "Certificado", "Puntos de emisión"];

    private EmpresaRequest empresaRequest = new();
    private TestDeIa.Shared.Responses.Empresa.EmpresaResponse? empresaActual;
    private readonly List<TestDeIa.Shared.Responses.Empresa.EmpresaResponse> empresas = [];
    private readonly List<CatalogoItemResponse> ambientesSri = [];
    private readonly List<CatalogoItemResponse> tiposEmision = [];
    private readonly List<BodegaResponse> bodegas = [];
    private bool isSaving;
    private bool showSaveConfirmation;
    private string saveConfirmationMessage = string.Empty;
    private bool showWorkflowModal;
    private bool showPuntosEmisionModal;
    private int currentStep = 1;
    private string? errorMessage;
    private string? statusMessage;
    private bool requiresAuthentication;
    private string? certificadoNombreArchivoActual;
    private string? logoPreviewDataUrl;
    private string? logoFileName;
    private Guid? selectedEmpresaId;
    private Guid? empresaNuevaPendienteDeActivarId;
    private bool isPlatformOwner;
    private string searchTerm = string.Empty;
    private EmpresaPuntoEmisionRequest puntoEmisionDraft = new() { Establecimiento = "001", PuntoEmision = "001" };
    private int? editingPuntoIndex;
    private const int PageSize = 8;
    private int totalCount;
    private int currentSkip;
    private IEnumerable<TestDeIa.Shared.Responses.Empresa.EmpresaResponse> VisibleEmpresas => empresas;
    private bool CanGoPrevious => currentSkip > 0;
    private bool CanGoNext => currentSkip + PageSize < totalCount;
    private int PageNumber => (currentSkip / PageSize) + 1;
    private int TotalPages => Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
    private IReadOnlyList<BodegaResponse> activeBodegas => selectedEmpresaId.HasValue
        ? bodegas.Where(current => current.IsActive).OrderBy(current => current.Nombre).ToList()
        : [];
    private int CurrentStep => currentStep;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var authenticationState = await AuthenticationStateProvider.GetAuthenticationStateAsync();
            isPlatformOwner = authenticationState.User.IsInRole(TestDeIa.Shared.Security.SecurityRoleNames.SuperAdministrador);
            await LoadCatalogosAsync();
            planesIniciales = await SaasApiClient.GetPlansAsync();
            await LoadAsync(resetPaging: true);

            if (NavigationManager.ToBaseRelativePath(NavigationManager.Uri)
                .Contains("origen=erp", StringComparison.OrdinalIgnoreCase))
            {
                statusMessage = isPlatformOwner
                    ? "Para operar el ERP necesitas seleccionar o crear una empresa propia. Las empresas de tus clientes permanecen aisladas."
                    : "Selecciona una empresa autorizada para continuar al ERP.";
            }
        }
        catch (HttpRequestException)
        {
            errorMessage = "No se pudo cargar la configuración. Intenta nuevamente.";
        }
    }

    private async Task LoadCatalogosAsync()
    {
        ambientesSri.Clear();
        tiposEmision.Clear();
        ambientesSri.AddRange(await CatalogosApiClient.GetItemsAsync("AMBIENTE_SRI", true));
        tiposEmision.AddRange(await CatalogosApiClient.GetItemsAsync("TIPO_EMISION", true));
    }

    private async Task LoadBodegasAsync()
    {
        bodegas.Clear();
        if (selectedEmpresaId.HasValue)
        {
            bodegas.AddRange(await EmpresaApiClient.GetBodegasAsync(selectedEmpresaId.Value));
        }
    }

    private async Task LoadAsync(bool resetPaging = false)
    {
        if (resetPaging)
        {
            currentSkip = 0;
        }

        errorMessage = null;
        requiresAuthentication = false;

        try
        {
            empresas.Clear();
            var page = await EmpresaApiClient.GetPagedAsync(searchTerm, currentSkip, PageSize);
            empresas.AddRange(page.Items);
            totalCount = page.TotalCount;

            if (empresas.Count == 0)
            {
                StartCreate();
                return;
            }

            var targetEmpresaId = selectedEmpresaId.HasValue && empresas.Any(current => current.Id == selectedEmpresaId.Value)
                ? selectedEmpresaId.Value
                : empresas[0].Id;

            await LoadEmpresaIntoEditorAsync(targetEmpresaId, openWorkflow: false);
        }
        catch (HttpRequestException exception)
        {
            requiresAuthentication = exception.StatusCode == System.Net.HttpStatusCode.Unauthorized;
            errorMessage = requiresAuthentication
                ? "Tu sesión del superadministrador expiró o dejó de ser válida. Inicia sesión nuevamente para continuar."
                : "No se pudo cargar la configuración de la empresa.";
        }
    }

    private async Task SaveAsync()
    {
        if (isSaving)
        {
            return;
        }
        isSaving = true;
        errorMessage = null;
        requiresAuthentication = false;
        statusMessage = null;
        var isUpdate = selectedEmpresaId.HasValue;
        empresaNuevaPendienteDeActivarId = null;

        try
        {
            var result = isUpdate && selectedEmpresaId.HasValue
                ? await EmpresaApiClient.UpdateAsync(selectedEmpresaId.Value, empresaRequest)
                : await EmpresaApiClient.CreateAsync(empresaRequest);

            if (!result.Succeeded)
            {
                errorMessage = result.ErrorMessage;
                requiresAuthentication = result.RequiresAuthentication;
                return;
            }

            selectedEmpresaId = result.Data?.Id;
            if (!isUpdate && isPlatformOwner)
            {
                // El propietario solo puede activar una empresa cuyo OwnerUserId
                // sea él mismo; GetMineAsync aplica ese límite en el backend.
                var empresasPropias = await EmpresaApiClient.GetMineAsync();
                selectedEmpresaId ??= empresasPropias
                    .FirstOrDefault(current => string.Equals(current.Ruc, empresaRequest.Ruc.Trim(), StringComparison.Ordinal))?.Id;

                if (selectedEmpresaId.HasValue)
                {
                    empresaNuevaPendienteDeActivarId = selectedEmpresaId;
                    await EmpresaSessionService.SetEmpresaIdAsync(selectedEmpresaId.Value);
                }
            }
            statusMessage = isUpdate
                ? "La empresa fue actualizada correctamente."
                : "La empresa fue creada correctamente.";
            EmpresaSessionService.NotifyBrandingChanged();
            showWorkflowModal = false;
            showPuntosEmisionModal = false;
            currentStep = 1;
            searchTerm = string.Empty;
            await LoadAsync(resetPaging: true);
            saveConfirmationMessage = isUpdate
                ? "La empresa se actualizó correctamente."
                : isPlatformOwner && empresaNuevaPendienteDeActivarId.HasValue
                    ? "La empresa se registró correctamente y quedó seleccionada como tu empresa operativa."
                    : "La empresa se registró correctamente.";
            showSaveConfirmation = true;
        }
        catch (HttpRequestException exception)
        {
            requiresAuthentication = exception.StatusCode == System.Net.HttpStatusCode.Unauthorized;
            errorMessage = requiresAuthentication
                ? "Tu sesión del superadministrador expiró o dejó de ser válida. Inicia sesión nuevamente para continuar."
                : "No se pudo guardar la configuración de la empresa.";
        }
        finally
        {
            isSaving = false;
        }
    }

    private void AcknowledgeSaveAsync()
    {
        showSaveConfirmation = false;
        if (!empresaNuevaPendienteDeActivarId.HasValue)
        {
            return;
        }

        var destination = isPlatformOwner ? "/mi-empresa/dashboard" : "/";
        NavigationManager.NavigateTo(destination, forceLoad: true);
    }

    private async Task OnCertificadoSelectedAsync(InputFileChangeEventArgs eventArgs)
    {
        errorMessage = null;
        statusMessage = null;

        var file = eventArgs.File;
        if (file is null)
        {
            return;
        }

        if (!file.Name.EndsWith(".p12", StringComparison.OrdinalIgnoreCase) &&
            !file.Name.EndsWith(".pfx", StringComparison.OrdinalIgnoreCase))
        {
            errorMessage = "Selecciona un archivo .p12 válido.";
            return;
        }

        await using var stream = file.OpenReadStream(5 * 1024 * 1024);
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream);

        empresaRequest.CertificadoNombreArchivo = file.Name;
        empresaRequest.CertificadoContenido = memoryStream.ToArray();
        certificadoNombreArchivoActual = file.Name;
    }

    private async Task OnLogoSelectedAsync(InputFileChangeEventArgs eventArgs)
    {
        errorMessage = null;
        statusMessage = null;
        var file = eventArgs.File;
        if (file is null) return;

        if (file.Size > 2 * 1024 * 1024)
        {
            errorMessage = "El logo no puede superar 2 MB.";
            return;
        }

        var mimeType = file.ContentType.ToLowerInvariant();
        if (mimeType is not ("image/png" or "image/jpeg" or "image/webp"))
        {
            errorMessage = "Selecciona un logo PNG, JPG o WebP.";
            return;
        }

        await using var stream = file.OpenReadStream(2 * 1024 * 1024);
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream);
        empresaRequest.LogoContenido = memoryStream.ToArray();
        empresaRequest.LogoMimeType = mimeType;
        empresaRequest.EliminarLogo = false;
        logoFileName = file.Name;
        logoPreviewDataUrl = $"data:{mimeType};base64,{Convert.ToBase64String(empresaRequest.LogoContenido)}";
    }

    private void RemoveLogo()
    {
        empresaRequest.LogoContenido = null;
        empresaRequest.LogoMimeType = null;
        empresaRequest.EliminarLogo = true;
        logoFileName = null;
        logoPreviewDataUrl = null;
    }

    private string GetLogoPreviewSource() => logoPreviewDataUrl ?? "brand/easymarket-wordmark.svg";

    private async Task SelectEmpresaAsync(Guid id)
    {
        await LoadEmpresaIntoEditorAsync(id, openWorkflow: true);
    }

    private async Task LoadEmpresaIntoEditorAsync(Guid id, bool openWorkflow)
    {
        selectedEmpresaId = id;
        await LoadBodegasAsync();
        empresaActual = await EmpresaApiClient.GetByIdAsync(id);

        if (empresaActual is null)
        {
            errorMessage = "No se pudo cargar la empresa seleccionada.";
            return;
        }

        empresaRequest = new EmpresaRequest
        {
            RazonSocial = empresaActual.RazonSocial,
            NombreComercial = empresaActual.NombreComercial,
            Ruc = empresaActual.Ruc,
            DireccionMatriz = empresaActual.DireccionMatriz,
            RegionCodigo = empresaActual.RegionCodigo,
            ProvinciaCodigo = empresaActual.ProvinciaCodigo,
            CiudadCodigo = empresaActual.CiudadCodigo,
            SectorCodigo = empresaActual.SectorCodigo,
            AmbienteSri = SriCatalogCodes.NormalizeAmbienteCode(empresaActual.AmbienteSri) ?? empresaActual.AmbienteSri,
            ModoDesarrollo = empresaActual.ModoDesarrollo,
            TipoEmision = SriCatalogCodes.NormalizeTipoEmisionCode(empresaActual.TipoEmision) ?? empresaActual.TipoEmision,
            ObligadoContabilidad = empresaActual.ObligadoContabilidad,
            ContribuyenteEspecial = empresaActual.ContribuyenteEspecial,
            RegimenRimpe = empresaActual.RegimenRimpe,
            AgenteRetencionResolucion = empresaActual.AgenteRetencionResolucion,
            CertificadoNombreArchivo = empresaActual.CertificadoNombreArchivo,
            IsActive = empresaActual.IsActive,
            PuntosEmision = empresaActual.PuntosEmision
                .Select(punto => new EmpresaPuntoEmisionRequest
                {
                    Id = punto.Id,
                    BodegaId = punto.BodegaId,
                    DireccionEstablecimiento = punto.DireccionEstablecimiento,
                    Establecimiento = punto.Establecimiento,
                    PuntoEmision = punto.PuntoEmision,
                    IsDefault = punto.IsDefault
                })
                .ToList()
        };

        certificadoNombreArchivoActual = empresaActual.CertificadoNombreArchivo;
        empresaRequest.LogoContenido = null;
        empresaRequest.LogoMimeType = null;
        empresaRequest.EliminarLogo = false;
        logoFileName = null;
        logoPreviewDataUrl = empresaActual.TieneLogoConfigurado
            ? await EmpresaApiClient.GetLogoDataUrlAsync(id)
            : null;
        currentStep = 1;
        showPuntosEmisionModal = false;
        if (openWorkflow)
        {
            showWorkflowModal = true;
        }
        StateHasChanged();
    }

    private void StartCreate()
    {
        selectedEmpresaId = null;
        empresaActual = null;
        certificadoNombreArchivoActual = null;
        logoPreviewDataUrl = null;
        logoFileName = null;
        empresaRequest = new EmpresaRequest
        {
            AmbienteSri = ambientesSri.FirstOrDefault()?.Codigo ?? "1",
            TipoEmision = tiposEmision.FirstOrDefault()?.Codigo ?? "1",
            IsActive = true,
            ModoDesarrollo = true,
            PuntosEmision = []
        };

        ResetPuntoEmisionDraft();
        currentStep = 1;
        showPuntosEmisionModal = false;
        showWorkflowModal = true;
    }

    private void AddPuntoEmision()
    {
        errorMessage = null;
        statusMessage = null;

        var normalizedEstablecimiento = puntoEmisionDraft.Establecimiento?.Trim() ?? string.Empty;
        var normalizedPuntoEmision = puntoEmisionDraft.PuntoEmision?.Trim() ?? string.Empty;

        if (!IsThreeDigitCode(normalizedEstablecimiento) || !IsThreeDigitCode(normalizedPuntoEmision))
        {
            errorMessage = "El establecimiento y el punto de emisión deben tener 3 dígitos numéricos.";
            return;
        }

        if (empresaRequest.PuntosEmision
            .Where((_, index) => !editingPuntoIndex.HasValue || index != editingPuntoIndex.Value)
            .Any(current =>
                string.Equals(current.Establecimiento?.Trim(), normalizedEstablecimiento, StringComparison.Ordinal) &&
                string.Equals(current.PuntoEmision?.Trim(), normalizedPuntoEmision, StringComparison.Ordinal)))
        {
            errorMessage = $"La combinación {normalizedEstablecimiento}-{normalizedPuntoEmision} ya está agregada.";
            return;
        }

        if (editingPuntoIndex.HasValue)
        {
            if (!IsValidPuntoIndex(editingPuntoIndex.Value))
            {
                ResetPuntoEmisionDraft();
                showPuntosEmisionModal = false;
                return;
            }

            empresaRequest.PuntosEmision[editingPuntoIndex.Value] = new EmpresaPuntoEmisionRequest
            {
                Id = selectedEmpresaId.HasValue ? puntoEmisionDraft.Id : null,
                BodegaId = puntoEmisionDraft.BodegaId,
                DireccionEstablecimiento = puntoEmisionDraft.DireccionEstablecimiento,
                Establecimiento = normalizedEstablecimiento,
                PuntoEmision = normalizedPuntoEmision,
                IsDefault = puntoEmisionDraft.IsDefault
            };
        }
        else
        {
            empresaRequest.PuntosEmision.Add(new EmpresaPuntoEmisionRequest
            {
                Id = selectedEmpresaId.HasValue ? puntoEmisionDraft.Id : null,
                BodegaId = puntoEmisionDraft.BodegaId,
                DireccionEstablecimiento = puntoEmisionDraft.DireccionEstablecimiento,
                Establecimiento = normalizedEstablecimiento,
                PuntoEmision = normalizedPuntoEmision,
                IsDefault = puntoEmisionDraft.IsDefault || empresaRequest.PuntosEmision.Count == 0
            });
        }

        if (puntoEmisionDraft.IsDefault || empresaRequest.PuntosEmision.Count == 1)
        {
            var targetIndex = editingPuntoIndex ?? (empresaRequest.PuntosEmision.Count - 1);
            SetDefaultPuntoEmision(targetIndex);
        }

        ResetPuntoEmisionDraft();
        showPuntosEmisionModal = false;
    }

    private void RemovePuntoEmision(int index)
    {
        errorMessage = null;
        statusMessage = null;

        if (!IsValidPuntoIndex(index))
        {
            return;
        }

        if (selectedEmpresaId.HasValue && empresaRequest.PuntosEmision.Count <= 1)
        {
            errorMessage = "La empresa debe conservar al menos un punto de emisión.";
            return;
        }

        var wasDefault = empresaRequest.PuntosEmision[index].IsDefault;
        empresaRequest.PuntosEmision.RemoveAt(index);
        NormalizeEditingIndexAfterRemove(index);

        if (wasDefault && empresaRequest.PuntosEmision.Count > 0)
        {
            empresaRequest.PuntosEmision[0].IsDefault = true;
        }
    }

    private void SetDefaultPuntoEmision(int index)
    {
        if (!IsValidPuntoIndex(index))
        {
            return;
        }

        for (var currentIndex = 0; currentIndex < empresaRequest.PuntosEmision.Count; currentIndex++)
        {
            empresaRequest.PuntosEmision[currentIndex].IsDefault = currentIndex == index;
        }
    }

    private void EditPuntoEmision(int index)
    {
        if (!IsValidPuntoIndex(index))
        {
            return;
        }

        var punto = empresaRequest.PuntosEmision[index];
        editingPuntoIndex = index;
        puntoEmisionDraft = new EmpresaPuntoEmisionRequest
        {
            Id = punto.Id,
            BodegaId = punto.BodegaId,
            DireccionEstablecimiento = punto.DireccionEstablecimiento,
            Establecimiento = punto.Establecimiento,
            PuntoEmision = punto.PuntoEmision,
            IsDefault = punto.IsDefault
        };

        showPuntosEmisionModal = true;
    }

    private void ResetPuntoEmisionDraft()
    {
        editingPuntoIndex = null;
        puntoEmisionDraft = new EmpresaPuntoEmisionRequest
        {
            Establecimiento = "001",
            PuntoEmision = "001",
            BodegaId = null,
            IsDefault = empresaRequest.PuntosEmision.Count == 0
        };
    }

    private bool IsValidPuntoIndex(int index)
    {
        return index >= 0 && index < empresaRequest.PuntosEmision.Count;
    }

    private static bool IsThreeDigitCode(string value)
    {
        return value.Length == 3 && value.All(char.IsDigit);
    }

    private void NormalizeEditingIndexAfterRemove(int removedIndex)
    {
        if (!editingPuntoIndex.HasValue)
        {
            return;
        }

        if (editingPuntoIndex.Value == removedIndex)
        {
            ResetPuntoEmisionDraft();
            showPuntosEmisionModal = false;
            return;
        }

        if (editingPuntoIndex.Value > removedIndex)
        {
            editingPuntoIndex--;
        }
    }

    private string GetBodegaName(Guid? bodegaId)
    {
        if (!bodegaId.HasValue || bodegaId.Value == Guid.Empty)
        {
            return "Sin bodega asignada";
        }

        return activeBodegas.FirstOrDefault(current => current.Id == bodegaId.Value)?.Nombre ?? "Bodega no disponible";
    }

    private string GetPuntosResumenDraft()
    {
        if (empresaRequest.PuntosEmision.Count == 0)
        {
            return "Todavía no hay puntos configurados.";
        }

        var principal = empresaRequest.PuntosEmision.FirstOrDefault(punto => punto.IsDefault) ?? empresaRequest.PuntosEmision.First();
        return empresaRequest.PuntosEmision.Count == 1
            ? $"Predeterminado: {principal.Establecimiento}-{principal.PuntoEmision}"
            : $"Predeterminado: {principal.Establecimiento}-{principal.PuntoEmision} + {empresaRequest.PuntosEmision.Count - 1} adicional(es)";
    }

    private void OpenWorkflowModal()
    {
        if (!selectedEmpresaId.HasValue && empresas.Count == 0)
        {
            StartCreate();
            return;
        }

        showWorkflowModal = true;
        errorMessage = null;
        statusMessage = null;
    }

    private void CloseWorkflowModal()
    {
        showWorkflowModal = false;
        showPuntosEmisionModal = false;
    }

    private void OpenPuntosEmisionModal()
    {
        ResetPuntoEmisionDraft();
        showPuntosEmisionModal = true;
    }

    private void ClosePuntosEmisionModal()
    {
        showPuntosEmisionModal = false;
        ResetPuntoEmisionDraft();
    }

    private void GoToStep(int step)
    {
        if (step >= 1 && step <= WorkflowSteps.Length)
        {
            currentStep = step;
        }
    }

    private Task OnEmpresaTabChanged(int tabIndex)
    {
        GoToStep(tabIndex + 1);
        return Task.CompletedTask;
    }

    private void OnInvalidEmpresaSubmit(EditContext context)
    {
        var generalFields = new[] { "RazonSocial", "Ruc", "DireccionMatriz", "AmbienteSri", "TipoEmision", "PlanInicialId" };
        if (generalFields.Any(field => context.GetValidationMessages(new FieldIdentifier(empresaRequest, field)).Any()))
        {
            currentStep = 1;
            return;
        }

        if (context.GetValidationMessages(new FieldIdentifier(empresaRequest, "PuntosEmision")).Any())
        {
            currentStep = 3;
        }
        else
        {
            currentStep = 2;
        }
    }

    private void GoPreviousStep()
    {
        if (currentStep > 1)
        {
            currentStep--;
        }
    }

    private void GoNextStep()
    {
        if (currentStep < WorkflowSteps.Length)
        {
            currentStep++;
        }
    }

    private static string GetPuntosResumen(TestDeIa.Shared.Responses.Empresa.EmpresaResponse empresa)
    {
        if (empresa.PuntosEmision.Count == 0)
        {
            return $"{empresa.Establecimiento}-{empresa.PuntoEmision}";
        }

        var principal = empresa.PuntosEmision.FirstOrDefault(punto => punto.IsDefault) ?? empresa.PuntosEmision.First();
        return empresa.PuntosEmision.Count == 1
            ? $"{principal.Establecimiento}-{principal.PuntoEmision}"
            : $"{principal.Establecimiento}-{principal.PuntoEmision} + {empresa.PuntosEmision.Count - 1}";
    }

    private static string GetAmbienteLabel(string? value) => SriCatalogCodes.GetAmbienteName(value);

    private static string GetTipoEmisionLabel(string? value) => SriCatalogCodes.GetTipoEmisionName(value);

    private Task SearchAsync() => LoadAsync(resetPaging: true);

    private async Task GoToPreviousPageAsync()
    {
        if (!CanGoPrevious)
        {
            return;
        }

        currentSkip = Math.Max(0, currentSkip - PageSize);
        await LoadAsync();
    }

    private async Task GoToNextPageAsync()
    {
        if (!CanGoNext)
        {
            return;
        }

        currentSkip += PageSize;
        await LoadAsync();
    }
}

