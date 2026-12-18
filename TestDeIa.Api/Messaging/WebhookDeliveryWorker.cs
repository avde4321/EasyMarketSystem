using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Api.Security;

namespace TestDeIa.Api.Messaging;

public sealed class WebhookDeliveryWorker(IServiceScopeFactory scopes, IHttpClientFactory clients, IDataProtectionProvider protection, ILogger<WebhookDeliveryWorker> logger) : BackgroundService
{
    private readonly IDataProtector protector = protection.CreateProtector("EasyMarket.Webhook.Secrets.v1");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessBatchAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Error procesando entregas de Webhook."); }
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDeIaDbContext>();
        var now = DateTimeOffset.UtcNow;
        var activeCompanies = await db.EmpresasEmisoras.IgnoreQueryFilters().AsNoTracking().Where(x => x.IsActive).Select(x => x.Id).ToArrayAsync(ct);
        if (activeCompanies.Length == 0) return;
        foreach (var companyId in activeCompanies.Where(x => x != Guid.Empty))
        {
            await db.WebhookDeliveries.IgnoreQueryFilters().Where(x => x.EmpresaId == companyId && x.Estado == "Procesando" && x.ProximoIntentoAt < now.AddMinutes(-3))
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Estado, "Pendiente").SetProperty(x => x.ProximoIntentoAt, now), ct);
            var ids = await db.WebhookDeliveries.IgnoreQueryFilters().Where(x => x.EmpresaId == companyId && x.Estado == "Pendiente" && x.ProximoIntentoAt <= now)
                .OrderBy(x => x.ProximoIntentoAt).Select(x => x.Id).Take(20).ToListAsync(ct);
            foreach (var id in ids)
            {
                ct.ThrowIfCancellationRequested();
                var claimed = await db.WebhookDeliveries.IgnoreQueryFilters().Where(x => x.EmpresaId == companyId && x.Id == id && x.Estado == "Pendiente" && x.ProximoIntentoAt <= DateTimeOffset.UtcNow)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Estado, "Procesando").SetProperty(x => x.Intentos, x => x.Intentos + 1), ct);
                if (claimed == 0) continue;
                var delivery = await db.WebhookDeliveries.IgnoreQueryFilters().Include(x => x.Subscription).SingleOrDefaultAsync(x => x.EmpresaId == companyId && x.Id == id, ct);
                if (delivery is null || delivery.EmpresaId == Guid.Empty || delivery.Subscription.EmpresaId != delivery.EmpresaId || !delivery.Subscription.IsActive)
                {
                    if (delivery is not null) { delivery.Estado = "Fallido"; delivery.RespuestaResumen = "Suscripción inactiva o relación de empresa inválida."; await db.SaveChangesAsync(ct); }
                    continue;
                }
                try
                {
                    var uri = new Uri(delivery.Subscription.UrlDestino, UriKind.Absolute);
                    _ = await WebhookNetworkGuard.ResolvePublicAddressesAsync(uri, ct);
                    var secret = protector.Unprotect(delivery.Subscription.SecretoProtegido);
                    using var message = new HttpRequestMessage(HttpMethod.Post, uri) { Content = new StringContent(delivery.PayloadJson, Encoding.UTF8, "application/json") };
                    message.Headers.TryAddWithoutValidation("X-EasyMarket-Signature", WebhookSignature.Compute(secret, delivery.PayloadJson));
                    message.Headers.TryAddWithoutValidation("X-EasyMarket-Event", delivery.Evento);
                    message.Headers.TryAddWithoutValidation("X-EasyMarket-Delivery", delivery.Id.ToString("D"));
                    using var response = await clients.CreateClient("WebhookDispatcher").SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct);
                    delivery.RespuestaHttp = (int)response.StatusCode;
                    // El receptor controla el cuerpo y podría devolver credenciales o datos personales.
                    delivery.RespuestaResumen = $"HTTP {(int)response.StatusCode}";
                    if (response.IsSuccessStatusCode) { delivery.Estado = "Entregado"; delivery.EntregadoAt = DateTimeOffset.UtcNow; }
                    else if ((int)response.StatusCode is >= 400 and < 500 and not (408 or 429)) delivery.Estado = "Fallido";
                    else RetryOrFail(delivery);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    delivery.RespuestaResumen = "No se pudo completar la entrega al destino.";
                    RetryOrFail(delivery);
                    logger.LogWarning("Webhook {DeliveryId} de empresa {EmpresaId} falló (intento {Attempts}).", delivery.Id, delivery.EmpresaId, delivery.Intentos);
                }
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private static void RetryOrFail(TestDeIa.Infrastructure.Persistence.Entities.WebhookDeliveryEntity delivery)
    {
        if (delivery.Intentos >= 8) { delivery.Estado = "Fallido"; return; }
        delivery.Estado = "Pendiente";
        var seconds = Math.Min(21_600, 30 * Math.Pow(2, Math.Max(0, delivery.Intentos - 1)));
        delivery.ProximoIntentoAt = DateTimeOffset.UtcNow.AddSeconds(seconds);
    }

}
