using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Alertas.Ports.In;
using TestDeIa.Infrastructure.Persistence;

namespace TestDeIa.Infrastructure;

public sealed class EmpresaAlertasWorker(IServiceScopeFactory scopes, ILogger<EmpresaAlertasWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await EvaluarEmpresasAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "Falló la evaluación periódica de alertas empresariales."); }
            await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
        }
    }

    private async Task EvaluarEmpresasAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDeIaDbContext>();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContextAccessor>();
        var service = scope.ServiceProvider.GetRequiredService<IEmpresaAlertasService>();
        tenant.IsSystemContext = true;
        // Trabajo global del sistema: lee solo IDs de empresas activas; cada evaluación posterior
        // recibe un EmpresaId explícito y el servicio vuelve a acotar cada consulta por ese tenant.
        var ids = await db.EmpresasEmisoras.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IsActive).Select(x => x.Id).ToListAsync(cancellationToken);
        foreach (var id in ids)
        {
            if (id == Guid.Empty) continue;
            try { await service.EvaluarAsync(id, cancellationToken); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception) { logger.LogError(exception, "Falló la evaluación de alertas para EmpresaId {EmpresaId}.", id); }
        }
    }
}
