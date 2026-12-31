using System.Net.Http.Json;
using TestDeIa.Shared.Responses.Dashboard;

namespace TestDeIa.Client.Services.Dashboard;

public sealed class DashboardApiClient(HttpClient httpClient)
{
    public async Task<DashboardComercialResponse> GetComercialAsync(CancellationToken ct) =>
        await httpClient.GetFromJsonAsync<DashboardComercialResponse>("api/dashboard/comercial", ct) ?? new();
    public async Task<DashboardPrediccionResponse> GetPrediccionAsync(CancellationToken ct) =>
        await httpClient.GetFromJsonAsync<DashboardPrediccionResponse>("api/dashboard/prediccion", ct) ?? new();
    public async Task<DashboardFinancialSummaryResponse> GetResumenAsync(CancellationToken ct = default) =>
        await httpClient.GetFromJsonAsync<DashboardFinancialSummaryResponse>("api/dashboard/resumen", ct) ?? new();
    public async Task<DashboardOverviewResponse> GetInsightsAsync() =>
        await httpClient.GetFromJsonAsync<DashboardOverviewResponse>("api/dashboard/insights") ?? new();
    public async Task<DashboardOperativoResponse> GetOperativoAsync() =>
        await httpClient.GetFromJsonAsync<DashboardOperativoResponse>("api/dashboard/operativo") ?? new();
    public async Task<DashboardOverviewResponse> GetOverviewAsync()
    {
        return await httpClient.GetFromJsonAsync<DashboardOverviewResponse>("api/dashboard/overview")
               ?? new DashboardOverviewResponse();
    }

    public async Task<DashboardCajeroOverviewResponse> GetCajeroOverviewAsync()
    {
        return await httpClient.GetFromJsonAsync<DashboardCajeroOverviewResponse>("api/dashboard/cajero")
               ?? new DashboardCajeroOverviewResponse();
    }

    public async Task<DashboardBodegueroOverviewResponse> GetBodegueroOverviewAsync()
    {
        return await httpClient.GetFromJsonAsync<DashboardBodegueroOverviewResponse>("api/dashboard/bodeguero")
               ?? new DashboardBodegueroOverviewResponse();
    }
}
