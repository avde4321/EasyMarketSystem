using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Cobranza.Ports.In;
using TestDeIa.Infrastructure.Persistence;

namespace TestDeIa.Api.Messaging;

public sealed class CobranzaReminderWorker(IServiceScopeFactory scopes, ILogger<CobranzaReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await EvaluateAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "Falló el ciclo periódico de cobranza."); }
            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }

    private async Task EvaluateAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDeIaDbContext>();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContextAccessor>();
        var cobranza = scope.ServiceProvider.GetRequiredService<ICobranzaService>();
        tenant.IsSystemContext = true;
        // Enumeración global de sistema limitada a IDs activos; cada evaluación exige ese EmpresaId y vuelve a filtrar cada lectura.
        var empresas = await db.EmpresasEmisoras.IgnoreQueryFilters().AsNoTracking().Where(x => x.IsActive).Select(x => x.Id).ToListAsync(cancellationToken);
        foreach (var empresaId in empresas)
        {
            if (empresaId == Guid.Empty) continue;
            try { await cobranza.EvaluarEmpresaAsync(empresaId, cancellationToken); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception) { logger.LogError(exception, "Falló evaluación de cobranza para EmpresaId {EmpresaId}.", empresaId); }
        }
    }
}
