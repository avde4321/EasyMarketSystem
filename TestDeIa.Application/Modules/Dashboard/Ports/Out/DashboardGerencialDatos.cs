using TestDeIa.Domain.Modules.Dashboard.Entities;
using TestDeIa.Shared.Responses.Dashboard;

namespace TestDeIa.Application.Modules.Dashboard.Ports.Out;

public sealed record DashboardGerencialDatos(
    DashboardResumenFinanciero Resumen,
    decimal VentasAnterior,
    IReadOnlyCollection<DashboardTopProducto> Productos,
    IReadOnlyCollection<DashboardTopProducto> Servicios,
    IReadOnlyCollection<DashboardProductividadUsuarioResponse> Productividad,
    IReadOnlyCollection<ProductoBodegaConsumoHistorico> Historial);

// Ruta de referencia para proveedores sin SP y para comparar resultados.
public static class DashboardGerencialReferencia
{
    public static async Task<DashboardGerencialDatos> CargarWidgetAsync(IDashboardAnalyticsRepository repo,
        DateTimeOffset desde, DateTimeOffset hasta, bool prediccion, CancellationToken ct)
    {
        if (prediccion)
            return new(new(), 0, [], [], [], await repo.GetConsumoHistoricoAsync(desde.AddDays(-60), hasta, 15, ct));
        var actual = await repo.GetTotalVentasAsync(desde, hasta, ct);
        var anterior = await repo.GetTotalVentasAsync(desde.AddYears(-1), hasta.AddYears(-1), ct);
        var productos = await repo.GetTopProductosVendidosAsync(desde, hasta, 5, ct);
        var servicios = await repo.GetTopServiciosVendidosAsync(desde, hasta, 5, ct);
        var usuarios = await repo.GetProductividadUsuariosAsync(desde, hasta, 8, ct);
        return new(new() { TotalVentasFacturadas = actual }, anterior, productos, servicios, usuarios, []);
    }

    public static async Task<DashboardGerencialDatos> CargarAsync(IDashboardAnalyticsRepository repo,
        DateTimeOffset desde, DateTimeOffset hasta, bool completo, bool paralelo, CancellationToken ct)
    {
        async Task<DashboardResumenFinanciero> Resumen() => completo
            ? await repo.GetResumenMensualAsync(desde, hasta, ct)
            : new() { TotalVentasFacturadas = await repo.GetTotalVentasAsync(desde, hasta, ct) };
        async Task<decimal> Anterior()
        {
            try { return await repo.GetTotalVentasAsync(desde.AddYears(-1), hasta.AddYears(-1), ct); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return 0m; }
        }
        async Task<IReadOnlyCollection<DashboardProductividadUsuarioResponse>> Usuarios()
        {
            try { return await repo.GetProductividadUsuariosAsync(desde, hasta, 8, ct); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return []; }
        }
        if (!paralelo)
        {
            var resumen = await Resumen();
            var productos = await repo.GetTopProductosVendidosAsync(desde, hasta, 5, ct);
            var servicios = await repo.GetTopServiciosVendidosAsync(desde, hasta, 5, ct);
            var historial = await repo.GetConsumoHistoricoAsync(desde.AddDays(-60), hasta, 15, ct);
            var anterior = await Anterior();
            var productividad = await Usuarios();
            return new(resumen, anterior, productos, servicios, productividad, historial);
        }
        var r = Resumen();
        var p = repo.GetTopProductosVendidosAsync(desde, hasta, 5, ct);
        var s = repo.GetTopServiciosVendidosAsync(desde, hasta, 5, ct);
        var h = repo.GetConsumoHistoricoAsync(desde.AddDays(-60), hasta, 15, ct);
        var a = Anterior();
        var u = Usuarios();
        await Task.WhenAll(r, p, s, h, a, u);
        return new(await r, await a, await p, await s, await u, await h);
    }
}
