using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Dashboard.Ports.Out;
using TestDeIa.Domain.Modules.Dashboard.Entities;

namespace TestDeIa.Infrastructure.Adapters.Out.Dashboard;

// Evita reentrenar SDCA para entradas idénticas; no comparte resultados entre empresas.
public sealed class CachedInventarioPredictivoService(InventarioPredictivoService inner, ITenantContextAccessor tenant,
    IMemoryCache cache, IOptions<DashboardSqlOptions> options) : IInventarioPredictivoService
{
    private sealed record Key(Guid EmpresaId, DateOnly Hoy, string Zona, string Fingerprint);

    public async Task<IReadOnlyCollection<DashboardAlertaPredictivaStock>> PredecirAlertasAsync(
        IReadOnlyCollection<ProductoBodegaConsumoHistorico> historial, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!options.Value.Enabled || options.Value.CacheSeconds <= 0) return await inner.PredecirAlertasAsync(historial, cancellationToken);
        if (tenant.IsPlatformOwner || tenant.EmpresaId is not Guid id || id == Guid.Empty)
            throw new UnauthorizedAccessException("Se requiere una empresa activa para el dashboard.");
        var input = historial.OrderBy(x => x.ProductoId).ThenBy(x => x.BodegaId).Select(x => new
        {
            x.ProductoId, x.BodegaId, x.CodigoProducto, x.NombreProducto, x.BodegaNombre, x.StockActual, x.StockMinimo,
            Dias = x.ConsumosDiarios.OrderBy(d => d.Fecha).Select(d => new { d.Fecha, d.Cantidad }).ToArray()
        }).ToArray();
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input)));
        var key = new Key(id, DateOnly.FromDateTime(DateTime.Now), TimeZoneInfo.Local.Id, fingerprint);
        if (cache.TryGetValue(key, out IReadOnlyCollection<DashboardAlertaPredictivaStock>? result) && result is not null) return result;
        result = await inner.PredecirAlertasAsync(historial, cancellationToken);
        cache.Set(key, result, TimeSpan.FromSeconds(Math.Clamp(options.Value.CacheSeconds, 1, 60)));
        return result;
    }
}
