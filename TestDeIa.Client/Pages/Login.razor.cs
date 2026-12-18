using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using TestDeIa.Client.Security;
using TestDeIa.Client.Services.Empresa;
using TestDeIa.Shared.Requests.Security;

namespace TestDeIa.Client.Pages;

public partial class Login
{
    [Inject]
    private SecurityApiClient SecurityApiClient { get; set; } = default!;

    [Inject]
    private AuthenticationStateProvider AuthenticationStateProvider { get; set; } = default!;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = default!;

    [Inject]
    private EmpresaSessionService EmpresaSessionService { get; set; } = default!;

    private readonly LoginRequest loginRequest = new();
    private bool isBusy;
    private string? errorMessage;
    private bool showPassword;
    private bool rotationPaused;
    private int featureIndex;
    private readonly CancellationTokenSource rotationCancellation = new();
    private static readonly (string Icon, string Title, string Description)[] features =
    [
        ("▤", "Facturación electrónica", "Emite comprobantes y recibe la autorización del SRI."),
        ("◇", "Inventario y bodegas", "Controla el stock y los movimientos de cada bodega."),
        ("▥", "Contabilidad y finanzas", "Asientos, balances y reportes al día."),
        ("♧", "Alertas IA", "Detecta productos en riesgo de desabastecimiento.")
    ];

    protected override void OnInitialized() => _ = RotateFeaturesAsync(rotationCancellation.Token);

    private async Task RotateFeaturesAsync(CancellationToken cancellation)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(4));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellation))
            {
                await InvokeAsync(() =>
                {
                    if (rotationPaused) return;
                    featureIndex = (featureIndex + 1) % features.Length;
                    StateHasChanged();
                });
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
    }

    private void SelectFeature(int index) => featureIndex = index;
    private void ToggleRotation() => rotationPaused = !rotationPaused;
    public void Dispose()
    {
        rotationCancellation.Cancel();
        rotationCancellation.Dispose();
    }

    private async Task LoginAsync()
    {
        isBusy = true;
        errorMessage = null;

        try
        {
            var response = await SecurityApiClient.LoginAsync(loginRequest);

            if (!response.Succeeded || string.IsNullOrWhiteSpace(response.Token))
            {
                errorMessage = response.ErrorMessage ?? "No se pudo iniciar sesion.";
                return;
            }

            if (response.ActiveEmpresaId.HasValue)
            {
                await EmpresaSessionService.SetEmpresaIdAsync(response.ActiveEmpresaId.Value);
            }
            else
            {
                await EmpresaSessionService.ClearEmpresaIdAsync();
            }

            // La empresa activa debe estar lista antes de notificar el cambio de identidad al layout.
            var provider = (TokenAuthenticationStateProvider)AuthenticationStateProvider;
            await provider.MarkUserAsAuthenticatedAsync(response.Token);

            NavigationManager.NavigateTo(response.Roles.Contains(TestDeIa.Shared.Security.SecurityRoleNames.SuperAdministrador, StringComparer.Ordinal)
                ? "/saas/dashboard" : "/dashboard");
        }
        catch (HttpRequestException)
        {
            errorMessage = "No se pudo conectar con la API.";
        }
        finally
        {
            isBusy = false;
        }
    }
}
