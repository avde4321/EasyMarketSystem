using Microsoft.AspNetCore.Components;
using TestDeIa.Client.Services.Dashboard;
using TestDeIa.Shared.Responses.Dashboard;

namespace TestDeIa.Client.Pages;

public partial class DashboardGerencial : IDisposable
{
    [Inject]
    private DashboardApiClient DashboardApiClient { get; set; } = default!;

    private DashboardOverviewResponse overview = new();
    private string? errorMessage;
    private bool isLoading = true;
    private bool insightsLoading = true;
    private string? insightsError;
    private DashboardFinancialSummaryResponse summary = new();
    private readonly CancellationTokenSource lifetime = new();
    private int? predictionCount;
    private bool predictionLoading;

    protected override async Task OnInitializedAsync()
    {
        await LoadSummaryAsync();
        if (!lifetime.IsCancellationRequested && errorMessage is null) await LoadInsightsAsync();
    }

    private async Task LoadSummaryAsync()
    {
        isLoading = true;
        errorMessage = null;
        try { summary = await DashboardApiClient.GetResumenAsync(lifetime.Token); }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (HttpRequestException) { errorMessage = "No se pudo cargar el resumen de la empresa activa."; }
        finally { isLoading = false; if (!lifetime.IsCancellationRequested) await InvokeAsync(StateHasChanged); }
    }

    private async Task RetrySummaryAsync()
    {
        await LoadSummaryAsync();
        if (!lifetime.IsCancellationRequested && errorMessage is null) await LoadInsightsAsync();
    }

    private async Task LoadInsightsAsync()
    {
        insightsLoading = true;
        insightsError = null;
        try
        {
            var data = await DashboardApiClient.GetComercialAsync(lifetime.Token);
            overview.TopProductos = data.TopProductos;
            overview.TopServicios = data.TopServicios;
            overview.ComparativoInteranual = data.ComparativoInteranual;
            overview.ProductividadUsuarios = data.ProductividadUsuarios;
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (HttpRequestException) { insightsError = "No se pudieron cargar los análisis adicionales."; }
        finally { insightsLoading = false; if (!lifetime.IsCancellationRequested) await InvokeAsync(StateHasChanged); }
    }

    public void Dispose()
    {
        lifetime.Cancel();
        lifetime.Dispose();
    }

    private decimal GetTopServiceWidth(DashboardTopProductoResponse servicio)
    {
        if (overview.TopServicios.Count == 0)
        {
            return 0m;
        }

        var maximo = overview.TopServicios.Max(current => current.TotalVendido);
        return maximo <= 0m ? 0m : Math.Round((servicio.TotalVendido / maximo) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    private string GetTrendClass()
    {
        return overview.ComparativoInteranual.PorcentajeVariacion >= 0m ? "trend-up" : "trend-down";
    }

    private static string GetRiskCssClass(string riesgo)
    {
        return riesgo switch
        {
            "Critico" => "risk-critical",
            "Alto" => "risk-high",
            "Medio" => "risk-medium",
            _ => "risk-low"
        };
    }

    private static string GetStrategyCssClass(string severidad)
    {
        return severidad switch
        {
            "Critico" => "strategy-critical",
            "Alto" => "strategy-high",
            _ => "strategy-info"
        };
    }

    private IReadOnlyCollection<ChartBarItem> GetFinancialBars()
    {
        var resumen = summary;
        var items = new[]
        {
            new ChartBarItem("Ventas", resumen.TotalVentasFacturadas, "sales-fill"),
            new ChartBarItem("Compras", resumen.TotalComprasRegistradas, "purchase-fill"),
            new ChartBarItem("Margen", resumen.MargenGananciaEstimado, "margin-fill")
        };

        var max = items.Max(current => Math.Abs(current.Amount));
        if (max <= 0m)
        {
            return items.Select(current => current with { Width = 0m }).ToArray();
        }

        return items
            .Select(current => current with
            {
                Width = Math.Max(4m, Math.Round((Math.Abs(current.Amount) / max) * 100m, 2, MidpointRounding.AwayFromZero))
            })
            .ToArray();
    }

    private decimal GetInventoryShare()
    {
        var total = summary.TotalVentasFacturadas;
        return total <= 0m ? 0m : Math.Round((summary.VentasInventario / total) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    private decimal GetServiceShare()
    {
        var total = summary.TotalVentasFacturadas;
        return total <= 0m ? 0m : Math.Round((summary.IngresosPorServicios / total) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    private decimal GetSellerWidth(decimal totalVentas)
    {
        if (overview.ProductividadUsuarios.Count == 0)
        {
            return 0m;
        }

        var max = overview.ProductividadUsuarios.Max(current => current.TotalVentas);
        return max <= 0m ? 0m : Math.Max(4m, Math.Round((totalVentas / max) * 100m, 2, MidpointRounding.AwayFromZero));
    }

    private sealed record ChartBarItem(string Label, decimal Amount, string CssClass)
    {
        public decimal Width { get; init; }
    }
}
