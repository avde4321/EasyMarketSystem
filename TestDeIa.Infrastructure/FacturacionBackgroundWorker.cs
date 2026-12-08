using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using TestDeIa.Application.Modules.Facturacion.Ports.In;
using TestDeIa.Application.Modules.Facturacion.Ports.Out;

namespace TestDeIa.Infrastructure;

public sealed class FacturacionBackgroundWorker : BackgroundService
{
    private readonly IServiceScopeFactory scopeFactory;
    private readonly IFacturaBackgroundQueue backgroundQueue;
    private readonly ILogger<FacturacionBackgroundWorker> logger;
    private readonly string workerId = $"{Environment.MachineName}-{Guid.NewGuid():N}";

    public FacturacionBackgroundWorker(
        IServiceScopeFactory scopeFactory,
        IFacturaBackgroundQueue backgroundQueue,
        ILogger<FacturacionBackgroundWorker> logger)
    {
        this.scopeFactory = scopeFactory;
        this.backgroundQueue = backgroundQueue;
        this.logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                readTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                Guid? queuedFacturaId = null;
                try
                {
                    var queueWait = System.Diagnostics.Stopwatch.StartNew();
                    queuedFacturaId = await backgroundQueue.DequeueAsync(readTimeout.Token);
                    queueWait.Stop();
                    using var scope = scopeFactory.CreateScope();
                    var coordinator = scope.ServiceProvider.GetRequiredService<IFacturacionBackgroundCoordinator>();
                    var processing = Stopwatch.StartNew();
                    await coordinator.ProcessFacturaAsync(queuedFacturaId.Value, workerId, stoppingToken);
                    processing.Stop();
                    logger.LogDebug(
                        "Factura de outbox procesada. Worker: {WorkerId}, FacturaId: {FacturaId}, EsperaColaMs: {EsperaColaMs}, DuracionMs: {DuracionMs}.",
                        workerId,
                        queuedFacturaId.Value,
                        queueWait.Elapsed.TotalMilliseconds,
                        processing.Elapsed.TotalMilliseconds);
                }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
                {
                    // El timeout activa el barrido durable; no se deja una lectura pendiente.
                }
                if (!queuedFacturaId.HasValue)
                {
                    using var scope = scopeFactory.CreateScope();
                    var coordinator = scope.ServiceProvider.GetRequiredService<IFacturacionBackgroundCoordinator>();
                    var processing = Stopwatch.StartNew();
                    await coordinator.ProcessPendingBatchAsync(10, workerId, stoppingToken);
                    processing.Stop();
                    logger.LogDebug(
                        "Barrido durable de facturas completado. Worker: {WorkerId}, EsperaColaMs: {EsperaColaMs}, DuracionMs: {DuracionMs}.",
                        workerId,
                        TimeSpan.FromSeconds(5).TotalMilliseconds,
                        processing.Elapsed.TotalMilliseconds);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Error procesando la cola de facturacion. EmpresaId: {EmpresaId}, UsuarioId: {UsuarioId}, Error: {Mensaje}",
                    null,
                    null,
                    exception.Message);
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }
}
