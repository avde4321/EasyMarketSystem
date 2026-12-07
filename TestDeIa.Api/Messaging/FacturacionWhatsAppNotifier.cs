using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Integraciones.Ports.In;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Shared.Requests.Integraciones;

namespace TestDeIa.Api.Messaging;

/// <summary>Busca facturas ya autorizadas, reclama cada envío con un lock distribuido SQL Server y registra su resultado.</summary>
public sealed class FacturacionWhatsAppNotifier(IServiceScopeFactory scopeFactory, ILogger<FacturacionWhatsAppNotifier> logger) : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(20);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessBatchAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "Error en el notificador automático de WhatsApp."); }
            await Task.Delay(ScanInterval, stoppingToken);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContextAccessor>();
        var db = scope.ServiceProvider.GetRequiredService<TestDeIaDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<IWhatsAppService>();
        tenant.IsSystemContext = true;

        var batch = await db.Facturas.AsNoTracking()
            .Join(db.EmpresaConfiguracionServicios.AsNoTracking(), f => f.EmpresaId, c => c.EmpresaId,
                (f, c) => new { Factura = f, Config = c })
            .Where(x => x.Config.WhatsAppHabilitado && x.Config.WhatsAppEnviarComprobantesAutomaticamente && x.Config.WhatsAppHabilitadoDesde != null &&
                        x.Config.WhatsAppApiToken != null && x.Config.WhatsAppPhoneId != null &&
                        x.Factura.Estado == FacturaEstado.AUTORIZADO && x.Factura.FechaAutorizacion >= x.Config.WhatsAppHabilitadoDesde &&
                        x.Factura.XmlFirmado != null && x.Factura.ClienteTelefono != null)
            .OrderBy(x => x.Factura.FechaAutorizacion ?? x.Factura.UpdatedAt)
            .Select(x => new { x.Factura.Id, x.Factura.EmpresaId })
            .Take(10).ToListAsync(cancellationToken);

        foreach (var item in batch)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var resource = $"EasyMarket:WhatsAppFactura:{item.EmpresaId:N}:{item.Id:N}";
            if (!await TryAcquireLockAsync(db, resource, cancellationToken)) continue;
            try
            {
                tenant.IsSystemContext = false;
                tenant.EmpresaId = item.EmpresaId;
                if (!await ShouldProcessAsync(db, item.EmpresaId, item.Id, cancellationToken)) continue;

                var factura = await db.Facturas.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == item.Id && x.EmpresaId == item.EmpresaId, cancellationToken);
                if (factura is null || string.IsNullOrWhiteSpace(factura.ClienteTelefono)) continue;

                try
                {
                    var result = await sender.EnviarComprobanteWhatsAppAsync(new EnviarWhatsAppDto
                    {
                        DocumentoId = factura.Id,
                        IdempotencyKey = $"FACTURA:{factura.Id:N}",
                        NumeroTelefono = factura.ClienteTelefono,
                        NombreCliente = factura.ClienteNombre,
                        TipoDoc = "Factura",
                        MensajePersonalizado = "Gracias por su compra."
                    }, item.EmpresaId, cancellationToken);

                    if (!result.Succeeded)
                        logger.LogWarning("El aviso automático de WhatsApp falló para factura {FacturaId} de empresa {EmpresaId}: {Error}", item.Id, item.EmpresaId, TrimMessage(result.Mensaje ?? result.Estado));
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning("Falló el envío automático de WhatsApp para factura {FacturaId} de empresa {EmpresaId}. Tipo={ErrorType}; Mensaje={Error}", item.Id, item.EmpresaId, exception.GetType().Name, TrimMessage(exception.GetBaseException().Message));
                }
            }
            finally
            {
                tenant.EmpresaId = null;
                tenant.IsSystemContext = true;
                await ReleaseLockAsync(db, resource, cancellationToken);
            }
        }
        tenant.EmpresaId = null;
        tenant.IsSystemContext = false;
    }

    private static async Task<bool> ShouldProcessAsync(TestDeIaDbContext db, Guid empresaId, Guid facturaId, CancellationToken cancellationToken)
    {
        var key = $"FACTURA:{facturaId:N}";
        // The idempotency key is looked up with an explicit tenant predicate because this worker scans all companies.
        var last = await db.WhatsAppNotificacionesLog.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.IdempotencyKey == key)
            .OrderByDescending(x => x.FechaEnvio).FirstOrDefaultAsync(cancellationToken);
        if (last is null || last.EstadoEnvio == Domain.Modules.Integraciones.Enums.EstadoEnvioWhatsApp.Pendiente) return true;
        if (last.EstadoEnvio is Domain.Modules.Integraciones.Enums.EstadoEnvioWhatsApp.Enviado or Domain.Modules.Integraciones.Enums.EstadoEnvioWhatsApp.EnProceso) return false;
        var delay = TimeSpan.FromMinutes(Math.Min(5 * Math.Pow(2, Math.Min(Math.Max(1, last.Intentos) - 1, 5)), 60));
        return last.FechaEnvio.Add(delay) <= DateTimeOffset.UtcNow;
    }

    private static async Task<bool> TryAcquireLockAsync(TestDeIaDbContext db, string resource, CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0; SELECT @result;";
        var parameter = command.CreateParameter(); parameter.ParameterName = "@resource"; parameter.Value = resource; command.Parameters.Add(parameter);
        var result = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        if (result >= 0) return true;
        await db.Database.CloseConnectionAsync();
        return false;
    }

    private static async Task ReleaseLockAsync(TestDeIaDbContext db, string resource, CancellationToken cancellationToken)
    {
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "EXEC sp_releaseapplock @Resource = @resource, @LockOwner = 'Session';";
            var parameter = command.CreateParameter(); parameter.ParameterName = "@resource"; parameter.Value = resource; command.Parameters.Add(parameter);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    private static string TrimMessage(string value) => value.Length <= 300 ? value : value[..300];
}
