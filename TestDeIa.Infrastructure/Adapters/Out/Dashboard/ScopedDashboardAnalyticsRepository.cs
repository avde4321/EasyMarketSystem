using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System.Runtime.CompilerServices;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Dashboard.Ports.Out;
using TestDeIa.Domain.Modules.Dashboard.Entities;
using TestDeIa.Shared.Responses.Dashboard;

namespace TestDeIa.Infrastructure.Adapters.Out.Dashboard;

// Each branch owns its DbContext; EF contexts must never be used concurrently.
public sealed class ScopedDashboardAnalyticsRepository(IServiceScopeFactory scopes, ITenantContextAccessor tenant,
    DashboardQueryGovernor governor, IOptions<DashboardSqlOptions> options, IMemoryCache cache)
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

    private sealed record CacheKey(Guid EmpresaId, DateTimeOffset Desde, DateTimeOffset Hasta, bool Completo, bool SoloResumen, string Zona);
    private sealed record WidgetKey(Guid EmpresaId, DateTimeOffset Desde, DateTimeOffset Hasta, bool Prediccion, string Zona);

    public async Task<DashboardGerencialDatos> GetWidgetAsync(DateTimeOffset from, DateTimeOffset to,
        bool prediccion, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (tenant.IsPlatformOwner || tenant.EmpresaId is not Guid id || id == Guid.Empty)
            throw new UnauthorizedAccessException("Se requiere una empresa activa para el dashboard.");
        if (to <= from) throw new ArgumentException("Período inválido.");
        if (!options.Value.Enabled)
            return await DashboardGerencialReferencia.CargarWidgetAsync(this, from, to, prediccion, ct);
        var key = new WidgetKey(id, from, to, prediccion, TimeZoneInfo.Local.Id);
        if (options.Value.CacheSeconds > 0 && cache.TryGetValue(key, out DashboardGerencialDatos? cached) && cached is not null)
            return cached;
        var result = await RunAsync(r => r.GetWidgetSqlAsync(id, from, to, prediccion,
            options.Value.CommandTimeoutSeconds, ct), ct, prediccion ? "PrediccionSql" : "ComercialSql");
        if (options.Value.CacheSeconds > 0)
            cache.Set(key, result, TimeSpan.FromSeconds(Math.Clamp(options.Value.CacheSeconds, 1, 60)));
        return result;
    }

    private async Task<DashboardGerencialDatos> SqlAsync(DateTimeOffset from, DateTimeOffset to, bool completo, bool solo, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (tenant.IsPlatformOwner || tenant.EmpresaId is not Guid id || id == Guid.Empty)
            throw new UnauthorizedAccessException("Se requiere una empresa activa para el dashboard.");
        var key = new CacheKey(id, from, to, completo, solo, TimeZoneInfo.Local.Id);
        if (options.Value.CacheSeconds > 0 && cache.TryGetValue(key, out DashboardGerencialDatos? cached) && cached is not null)
            return cached;
        var result = await RunAsync(r => r.GetGerencialSqlAsync(id, from, to, completo, solo,
            options.Value.CommandTimeoutSeconds, ct), ct, solo ? "ResumenSql" : "GerencialSql");
        // Solo resultados completos y exitosos; TTL absoluto, nunca errores.
        if (options.Value.CacheSeconds > 0)
            cache.Set(key, result, TimeSpan.FromSeconds(Math.Clamp(options.Value.CacheSeconds, 1, 60)));
        return result;
    }

    public Task<DashboardGerencialDatos> GetGerencialAsync(DateTimeOffset from, DateTimeOffset to, bool completo, CancellationToken ct = default) =>
        options.Value.Enabled ? SqlAsync(from, to, completo, false, ct)
            : DashboardGerencialReferencia.CargarAsync(this, from, to, completo, true, ct);

    public Task<DashboardOperativoResponse> GetOperationalSignalsAsync(Guid id, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => RunAsync(r => r.GetOperationalSignalsAsync(id, from, to, ct), ct);
    public async Task<DashboardResumenFinanciero> GetResumenMensualAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) =>
        options.Value.Enabled ? (await SqlAsync(from, to, true, true, ct)).Resumen : await RunAsync(r => r.GetResumenMensualAsync(from, to, ct), ct);
    public Task<IReadOnlyCollection<DashboardTopProducto>> GetTopProductosVendidosAsync(DateTimeOffset from, DateTimeOffset to, int take, CancellationToken ct = default) => RunAsync(r => r.GetTopProductosVendidosAsync(from, to, take, ct), ct);
    public Task<IReadOnlyCollection<DashboardTopProducto>> GetTopServiciosVendidosAsync(DateTimeOffset from, DateTimeOffset to, int take, CancellationToken ct = default) => RunAsync(r => r.GetTopServiciosVendidosAsync(from, to, take, ct), ct);
    public Task<IReadOnlyCollection<ProductoBodegaConsumoHistorico>> GetConsumoHistoricoAsync(DateTimeOffset from, DateTimeOffset to, int take, CancellationToken ct = default) => RunAsync(r => r.GetConsumoHistoricoAsync(from, to, take, ct), ct);
    public Task<decimal> GetTotalVentasAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => RunAsync(r => r.GetTotalVentasAsync(from, to, ct), ct);
    public Task<IReadOnlyCollection<DashboardProductividadUsuarioResponse>> GetProductividadUsuariosAsync(DateTimeOffset from, DateTimeOffset to, int take, CancellationToken ct = default) => RunAsync(r => r.GetProductividadUsuariosAsync(from, to, take, ct), ct);
    public Task<DashboardCajeroOverviewResponse> GetCajeroOverviewAsync(Guid user, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => RunAsync(r => r.GetCajeroOverviewAsync(user, from, to, ct), ct);
    public Task<DashboardBodegueroOverviewResponse> GetBodegueroOverviewAsync(DateTimeOffset dayFrom, DateTimeOffset dayTo, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => RunAsync(r => r.GetBodegueroOverviewAsync(dayFrom, dayTo, from, to, ct), ct);
}
