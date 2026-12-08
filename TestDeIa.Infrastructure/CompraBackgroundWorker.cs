using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using TestDeIa.Application.Modules.Compras.Ports.In;
using TestDeIa.Application.Modules.Compras.Ports.Out;

namespace TestDeIa.Infrastructure;

public sealed class CompraBackgroundWorker : BackgroundService
{
    private readonly IServiceScopeFactory scopeFactory;
    private readonly ICompraBackgroundQueue backgroundQueue;
    private readonly ILogger<CompraBackgroundWorker> logger;
    private readonly string workerId = $"{Environment.MachineName}-{Guid.NewGuid():N}";

    public CompraBackgroundWorker(
        IServiceScopeFactory scopeFactory,
        ICompraBackgroundQueue backgroundQueue,
        ILogger<CompraBackgroundWorker> logger)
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
                Guid? queuedCompraId = null;
                var queueWait = Stopwatch.StartNew();
                try
                {
                    queuedCompraId = await backgroundQueue.DequeueAsync(readTimeout.Token);
                }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
                {
                    // El timeout solo activa el sondeo durable. No deja lectores pendientes en el Channel.
                }
                queueWait.Stop();

                using var scope = scopeFactory.CreateScope();
                var coordinator = scope.ServiceProvider.GetRequiredService<ICompraBackgroundCoordinator>();
                var processing = Stopwatch.StartNew();

                if (queuedCompraId.HasValue)
                {
                    await coordinator.ProcessCompraAsync(queuedCompraId.Value, workerId, stoppingToken);
                }
                else
                {
                    await coordinator.ProcessPendingBatchAsync(10, workerId, stoppingToken);
                }
                processing.Stop();
                logger.LogDebug(
                    "Lote de liquidaciones procesado. Worker: {WorkerId}, Modo: {Modo}, EsperaColaMs: {EsperaColaMs}, DuracionMs: {DuracionMs}.",
                    workerId,
                    queuedCompraId.HasValue ? "senal" : "barrido_durable",
                    queueWait.Elapsed.TotalMilliseconds,
                    processing.Elapsed.TotalMilliseconds);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Error procesando la cola de liquidaciones de compra.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }
}
