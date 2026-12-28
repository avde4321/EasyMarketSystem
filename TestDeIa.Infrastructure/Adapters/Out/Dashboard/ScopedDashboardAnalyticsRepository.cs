using Microsoft.Extensions.DependencyInjection;
using System.Runtime.CompilerServices;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Dashboard.Ports.Out;
using TestDeIa.Domain.Modules.Dashboard.Entities;
using TestDeIa.Shared.Responses.Dashboard;

namespace TestDeIa.Infrastructure.Adapters.Out.Dashboard;

// Each branch owns its DbContext; EF contexts must never be used concurrently.
public sealed class ScopedDashboardAnalyticsRepository(IServiceScopeFactory scopes, ITenantContextAccessor tenant, DashboardQueryGovernor governor)
    : IDashboardAnalyticsRepository
{
    private Task<T> RunAsync<T>(Func<EfDashboardAnalyticsRepository, Task<T>> query, CancellationToken ct,
        [CallerMemberName] string operation = "")
    {
        var empresaId = tenant.EmpresaId;
        if (tenant.IsPlatformOwner || empresaId is null || empresaId == Guid.Empty)
            throw new UnauthorizedAccessException("Se requiere una empresa activa para el dashboard.");
        var userId = tenant.UserId;
        var apiKey = tenant.IsApiKeyContext;
        return governor.RunAsync(empresaId.Value, operation, async () =>
        {
            await using var scope = scopes.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ITenantContextAccessor>();
            context.EmpresaId = empresaId; context.UserId = userId; context.IsSystemContext = false;
            context.IsPlatformOwner = false; context.IsApiKeyContext = apiKey;
            var repository = scope.ServiceProvider.GetRequiredService<EfDashboardAnalyticsRepository>();
            return await query(repository);
        }, ct);
    }

    public Task<DashboardOperativoResponse> GetOperationalSignalsAsync(Guid id, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => RunAsync(r => r.GetOperationalSignalsAsync(id, from, to, ct), ct);
    public Task<DashboardResumenFinanciero> GetResumenMensualAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => RunAsync(r => r.GetResumenMensualAsync(from, to, ct), ct);
    public Task<IReadOnlyCollection<DashboardTopProducto>> GetTopProductosVendidosAsync(DateTimeOffset from, DateTimeOffset to, int take, CancellationToken ct = default) => RunAsync(r => r.GetTopProductosVendidosAsync(from, to, take, ct), ct);
    public Task<IReadOnlyCollection<DashboardTopProducto>> GetTopServiciosVendidosAsync(DateTimeOffset from, DateTimeOffset to, int take, CancellationToken ct = default) => RunAsync(r => r.GetTopServiciosVendidosAsync(from, to, take, ct), ct);
    public Task<IReadOnlyCollection<ProductoBodegaConsumoHistorico>> GetConsumoHistoricoAsync(DateTimeOffset from, DateTimeOffset to, int take, CancellationToken ct = default) => RunAsync(r => r.GetConsumoHistoricoAsync(from, to, take, ct), ct);
    public Task<decimal> GetTotalVentasAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => RunAsync(r => r.GetTotalVentasAsync(from, to, ct), ct);
    public Task<IReadOnlyCollection<DashboardProductividadUsuarioResponse>> GetProductividadUsuariosAsync(DateTimeOffset from, DateTimeOffset to, int take, CancellationToken ct = default) => RunAsync(r => r.GetProductividadUsuariosAsync(from, to, take, ct), ct);
    public Task<DashboardCajeroOverviewResponse> GetCajeroOverviewAsync(Guid user, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => RunAsync(r => r.GetCajeroOverviewAsync(user, from, to, ct), ct);
    public Task<DashboardBodegueroOverviewResponse> GetBodegueroOverviewAsync(DateTimeOffset dayFrom, DateTimeOffset dayTo, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => RunAsync(r => r.GetBodegueroOverviewAsync(dayFrom, dayTo, from, to, ct), ct);
}
