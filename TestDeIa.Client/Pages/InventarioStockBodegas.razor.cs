using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using TestDeIa.Client.Services.Inventario;
using TestDeIa.Shared.Responses.Inventario;

namespace TestDeIa.Client.Pages;

public partial class InventarioStockBodegas
{
    [Inject]
    private InventarioApiClient InventarioApiClient { get; set; } = default!;

    private readonly List<BodegaStockConsultaResponse> bodegas = [];
    private readonly List<ProductoStockConsultaResponse> productos = [];
    private const int PageSize = 12;
    private string searchTerm = string.Empty;
    private string selectedBodegaIdString = string.Empty;
    private int currentSkip;
    private int totalCount;
    private bool isLoading = true;
    private string? errorMessage;
    private readonly CancellationTokenSource refreshCancellation = new();

    private Guid? selectedBodegaId => Guid.TryParse(selectedBodegaIdString, out var id) ? id : null;
    private bool CanGoPrevious => currentSkip > 0;
    private bool CanGoNext => currentSkip + PageSize < totalCount;
    private int PageNumber => currentSkip / PageSize + 1;
    private int TotalPages => Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
    private string StockScope => selectedBodegaId is { } id
        ? bodegas.FirstOrDefault(bodega => bodega.Id == id)?.Nombre ?? "bodega seleccionada"
        : "consolidada";

    protected override async Task OnInitializedAsync()
    {
        try
        {
            bodegas.AddRange(await InventarioApiClient.GetBodegasStockAsync());
            await LoadAsync(resetPaging: true);
            _ = RefreshPeriodicallyAsync(refreshCancellation.Token);
        }
        catch (HttpRequestException)
        {
            errorMessage = "No fue posible consultar el inventario. Verifica tu conexión e inténtalo nuevamente.";
            isLoading = false;
        }
    }

    private async Task RefreshPeriodicallyAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await InvokeAsync(async () =>
                {
                    if (!isLoading)
                    {
                        await LoadAsync();
                    }
                });
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // El polling termina al abandonar la pantalla.
        }
    }

    public ValueTask DisposeAsync()
    {
        refreshCancellation.Cancel();
        refreshCancellation.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task RefreshAsync() => LoadAsync();
    private Task SearchAsync() => LoadAsync(resetPaging: true);
    private Task OnBodegaChangedAsync() => LoadAsync(resetPaging: true);

    private async Task HandleSearchKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key == "Enter")
        {
            await SearchAsync();
        }
    }

    private async Task LoadAsync(bool resetPaging = false)
    {
        if (resetPaging)
        {
            currentSkip = 0;
        }

        isLoading = true;
        errorMessage = null;
        try
        {
            var page = await InventarioApiClient.GetStockPorBodegaAsync(searchTerm, currentSkip, PageSize, selectedBodegaId);
            productos.Clear();
            productos.AddRange(page.Items);
            totalCount = page.TotalCount;
        }
        catch (HttpRequestException)
        {
            productos.Clear();
            totalCount = 0;
            errorMessage = "No se pudo actualizar el stock. Revisa la conexión e inténtalo otra vez.";
        }
        finally
        {
            isLoading = false;
        }
    }

    private async Task PreviousPageAsync()
    {
        if (!CanGoPrevious) return;
        currentSkip = Math.Max(0, currentSkip - PageSize);
        await LoadAsync();
    }

    private async Task NextPageAsync()
    {
        if (!CanGoNext) return;
        currentSkip += PageSize;
        await LoadAsync();
    }
}
