using TestDeIa.Shared.Responses.Dashboard;

namespace TestDeIa.Application.Modules.Dashboard.Ports.In;

public interface IDashboardUseCase
{
    Task<DashboardComercialResponse> GetComercialAsync(CancellationToken cancellationToken = default);
    Task<DashboardPrediccionResponse> GetPrediccionAsync(CancellationToken cancellationToken = default);
    Task<DashboardFinancialSummaryResponse> GetResumenAsync(CancellationToken cancellationToken = default);
    Task<DashboardOverviewResponse> GetInsightsAsync(CancellationToken cancellationToken = default);
    Task<DashboardOperativoResponse> GetOperativoAsync(Guid empresaId, CancellationToken cancellationToken = default);
    Task<DashboardOverviewResponse> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<DashboardCajeroOverviewResponse> GetCajeroOverviewAsync(Guid usuarioId, CancellationToken cancellationToken = default);
    Task<DashboardBodegueroOverviewResponse> GetBodegueroOverviewAsync(CancellationToken cancellationToken = default);
}
