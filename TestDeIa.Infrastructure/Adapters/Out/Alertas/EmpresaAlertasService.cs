using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Adapters.Out.Dashboard;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Alertas.Ports.In;
using TestDeIa.Domain.Modules.Alertas;
using TestDeIa.Domain.Modules.Sri;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Responses.Alertas;

namespace TestDeIa.Infrastructure.Adapters.Out.Alertas;

public sealed class EmpresaAlertasService(TestDeIaDbContext db, ITenantContextAccessor tenant, DashboardQueryGovernor governor) : IEmpresaAlertasService
{
    private sealed record Candidate(string Key, AlertaSeverity Severity, string Module, Guid? ReferenceId, string Title, string Detail, string Link);

    public Task EvaluarAsync(Guid empresaId, CancellationToken cancellationToken)
    {
        EnsureEmpresa(empresaId);
        return governor.RunAsync(empresaId, nameof(EvaluarAsync), async () =>
        {
            await EvaluarCoreAsync(empresaId, cancellationToken);
            return true;
        }, cancellationToken);
    }

    private async Task EvaluarCoreAsync(Guid empresaId, CancellationToken cancellationToken)
    {
        EnsureEmpresa(empresaId);
        var now = DateTimeOffset.UtcNow;
        var config = await db.EmpresaAlertaConfiguraciones.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId)
            .Select(x => new AlertaConfiguracionResponse(x.CertificadoAvisoDias, x.SriPendienteHoras, x.RetencionPlazoDias))
            .SingleOrDefaultAsync(cancellationToken) ?? new AlertaConfiguracionResponse(30, 2, 5);
        var candidates = new List<Candidate>();

        var certificates = await db.CertificadosDigitalesEmpresa.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.IsActive)
            .Select(x => new { x.Id, x.Nombre, x.FechaFinVigencia })
            .ToListAsync(cancellationToken);
        foreach (var cert in certificates)
        {
            if (cert.FechaFinVigencia.Date > now.AddDays(Math.Clamp(config.CertificadoAvisoDias, 1, 365)).Date) continue;
            var severity = AlertaRules.Certificado(cert.FechaFinVigencia, now, config.CertificadoAvisoDias);
            var days = Math.Ceiling((cert.FechaFinVigencia.Date - now.Date).TotalDays);
            candidates.Add(new($"certificado:{cert.Id}", severity, "Certificados", cert.Id,
                days < 0 ? "Certificado digital vencido" : "Próximo vencimiento de certificado",
                $"{cert.Nombre}: {(days < 0 ? $"venció hace {Math.Abs(days):0} día(s)" : $"vence en {days:0} día(s)")}.", "empresa/certificados"));
        }

        var pendingSince = now.AddHours(-Math.Clamp(config.SriPendienteHoras, 1, 720));
        var sriItems = await db.ColaProcesamientoSRI.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId &&
                ((x.Estado == SriOutboxEstados.Pendiente || x.Estado == SriOutboxEstados.Generado || x.Estado == SriOutboxEstados.Firmado || x.Estado == SriOutboxEstados.EnProceso) && x.CreatedAt <= pendingSince ||
                 x.Estado == SriOutboxEstados.Error || x.Estado == SriOutboxEstados.NoAutorizado || x.Estado == SriOutboxEstados.Devuelta || x.Estado == SriOutboxEstados.Devuelto))
            .OrderBy(x => x.CreatedAt).Take(500)
            .Select(x => new { x.Id, x.TipoDocumentoId, x.Estado, x.Mensaje, x.UltimoError, x.CreatedAt })
            .ToListAsync(cancellationToken);
        foreach (var item in sriItems)
        {
            var failed = item.Estado == SriOutboxEstados.Error || item.Estado == SriOutboxEstados.NoAutorizado || item.Estado == SriOutboxEstados.Devuelta || item.Estado == SriOutboxEstados.Devuelto;
            candidates.Add(new($"sri:{item.Id}", failed ? AlertaSeverity.Critica : AlertaSeverity.Advertencia, "Facturacion", item.Id,
                failed ? "Comprobante con error o rechazado por el SRI" : "Comprobante pendiente de respuesta del SRI",
                $"{item.TipoDocumentoId} · {item.Estado}: {item.UltimoError ?? item.Mensaje ?? "requiere seguimiento"}", "facturacion/comprobantes"));
        }

        var esAgenteRetencion = await db.EmpresasEmisoras.AsNoTracking()
            .Where(x => x.Id == empresaId)
            .Select(x => x.AgenteRetencionResolucion != null && x.AgenteRetencionResolucion != "")
            .SingleOrDefaultAsync(cancellationToken);
        var firstRetentionWarning = now.AddDays(1 - Math.Clamp(config.RetencionPlazoDias, 1, 90));
        var purchases = esAgenteRetencion
            ? await db.Compras.AsNoTracking()
                .Where(x => x.EmpresaId == empresaId && x.EstadoCompra != "Anulada" && x.FechaEmision <= firstRetentionWarning &&
                    !db.ComprobantesRetencion.Any(r => r.EmpresaId == empresaId && r.CompraId == x.Id))
                .OrderBy(x => x.FechaEmision).Take(500)
                .Select(x => new { x.Id, x.Secuencial, x.FechaEmision, x.ProveedorId })
                .ToListAsync(cancellationToken)
            : [];
        foreach (var purchase in purchases)
        {
            var due = purchase.FechaEmision.AddDays(Math.Clamp(config.RetencionPlazoDias, 1, 90));
            candidates.Add(new($"retencion:{purchase.Id}", AlertaRules.Vencimiento(due, now), "Compras", purchase.Id,
                "Compra pendiente de revisar por retención", $"Compra {purchase.Secuencial} supera el umbral configurado de {config.RetencionPlazoDias} días sin retención vinculada.", "retenciones/aplicar"));
        }

        var lowStocks = await db.ProductosBodega.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.EsActivo && x.Producto.IsActive && x.Producto.ControlaStock &&
                (x.StockMinimo > 0 && x.StockActual <= x.StockMinimo || x.Producto.StockMinimo.HasValue && x.StockMinimo == 0 && x.StockActual <= x.Producto.StockMinimo.Value))
            .OrderBy(x => x.StockActual).Take(1000)
            .Select(x => new { x.ProductoId, x.BodegaId, Producto = x.Producto.Nombre, x.StockActual, Minimo = x.StockMinimo > 0 ? x.StockMinimo : x.Producto.StockMinimo ?? 0 })
            .ToListAsync(cancellationToken);
        foreach (var stock in lowStocks)
            candidates.Add(new($"stock:{stock.ProductoId}:{stock.BodegaId}", AlertaSeverity.Advertencia, "Inventario", stock.ProductoId,
                "Existencia bajo el mínimo", $"{stock.Producto}: {stock.StockActual:0.##} disponible(s); mínimo {stock.Minimo:0.##}.", "inventario/productos"));

        var open = await db.EmpresaAlertas.AsNoTracking().Where(x => x.EmpresaId == empresaId && (x.Estado == nameof(AlertaState.Activa) || x.Estado == nameof(AlertaState.Revisada)))
            .Select(x => new { x.Id, x.Clave, x.Estado })
            .ToListAsync(cancellationToken);
        var byKey = open.ToDictionary(x => x.Clave, StringComparer.Ordinal);
        var currentKeys = candidates.Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
        EmpresaAlertaEntity Track(Guid id, string clave, string estado)
        {
            var local = db.EmpresaAlertas.Local.FirstOrDefault(x => x.Id == id);
            if (local is not null) return local;
            var stub = new EmpresaAlertaEntity { Id = id, EmpresaId = empresaId, Clave = clave, Estado = estado };
            db.EmpresaAlertas.Attach(stub);
            return stub;
        }
        foreach (var stale in open.Where(x => !currentKeys.Contains(x.Clave)))
        {
            var alert = Track(stale.Id, stale.Clave, stale.Estado);
            alert.Estado = nameof(AlertaState.Resuelta);
            db.Entry(alert).Property(x => x.Estado).IsModified = true;
        }
        foreach (var candidate in candidates)
        {
            EmpresaAlertaEntity alert;
            var existing = byKey.TryGetValue(candidate.Key, out var row);
            if (!existing)
            {
                alert = new EmpresaAlertaEntity { EmpresaId = empresaId, Clave = candidate.Key, DetectadaAt = now };
                db.EmpresaAlertas.Add(alert);
            }
            else alert = Track(row!.Id, row.Clave, row.Estado);
            if (alert.Estado != nameof(AlertaState.Revisada)) alert.Estado = nameof(AlertaState.Activa);
            alert.Severidad = candidate.Severity.ToString();
            alert.Modulo = candidate.Module;
            alert.ReferenciaId = candidate.ReferenceId;
            alert.Titulo = candidate.Title;
            alert.Detalle = candidate.Detail.Length <= 1000 ? candidate.Detail : candidate.Detail[..997] + "...";
            alert.Enlace = candidate.Link;
            alert.UltimaEvaluacionAt = now;
            if (existing)
            {
                var entry = db.Entry(alert);
                entry.Property(x => x.Estado).IsModified = true;
                entry.Property(x => x.Severidad).IsModified = true;
                entry.Property(x => x.Modulo).IsModified = true;
                entry.Property(x => x.ReferenciaId).IsModified = true;
                entry.Property(x => x.Titulo).IsModified = true;
                entry.Property(x => x.Detalle).IsModified = true;
                entry.Property(x => x.Enlace).IsModified = true;
                entry.Property(x => x.UltimaEvaluacionAt).IsModified = true;
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<AlertaResumenResponse> ObtenerResumenAsync(CancellationToken cancellationToken)
    {
        var empresaId = RequireCurrentEmpresa();
        await EvaluarAsync(empresaId, cancellationToken);
        var counts = await db.EmpresaAlertas.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.Estado == nameof(AlertaState.Activa))
            .GroupBy(x => x.Severidad).Select(x => new { Severity = x.Key, Count = x.Count() }).ToListAsync(cancellationToken);
        var critical = counts.SingleOrDefault(x => x.Severity == nameof(AlertaSeverity.Critica))?.Count ?? 0;
        var warnings = counts.SingleOrDefault(x => x.Severity == nameof(AlertaSeverity.Advertencia))?.Count ?? 0;
        var info = counts.SingleOrDefault(x => x.Severity == nameof(AlertaSeverity.Informativa))?.Count ?? 0;
        return new(critical, warnings, info, critical + warnings + info, DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<AlertaResponse>> ListarAsync(bool incluirRevisadas, CancellationToken cancellationToken)
    {
        var empresaId = RequireCurrentEmpresa();
        await EvaluarAsync(empresaId, cancellationToken);
        var query = db.EmpresaAlertas.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.Estado != nameof(AlertaState.Resuelta));
        if (!incluirRevisadas) query = query.Where(x => x.Estado == nameof(AlertaState.Activa));
        return await query.OrderByDescending(x => x.Severidad).ThenByDescending(x => x.DetectadaAt)
            .Take(500).Select(x => new AlertaResponse(x.Id, x.Severidad, x.Modulo, x.Titulo, x.Detalle, x.Enlace, x.Estado, x.DetectadaAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> MarcarRevisadaAsync(Guid alertaId, CancellationToken cancellationToken)
    {
        var empresaId = RequireCurrentEmpresa();
        var alert = await db.EmpresaAlertas.SingleOrDefaultAsync(x => x.EmpresaId == empresaId && x.Id == alertaId, cancellationToken);
        if (alert is null || alert.Estado == nameof(AlertaState.Resuelta)) return false;
        alert.Estado = nameof(AlertaState.Revisada);
        alert.RevisadaAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<AlertaConfiguracionResponse> ObtenerConfiguracionAsync(CancellationToken cancellationToken)
    {
        var empresaId = RequireCurrentEmpresa();
        var config = await db.EmpresaAlertaConfiguraciones.AsNoTracking().SingleOrDefaultAsync(x => x.EmpresaId == empresaId, cancellationToken);
        return config is null ? new(30, 2, 5) : new(config.CertificadoAvisoDias, config.SriPendienteHoras, config.RetencionPlazoDias);
    }

    public async Task ActualizarConfiguracionAsync(AlertaConfiguracionResponse config, CancellationToken cancellationToken)
    {
        var empresaId = RequireCurrentEmpresa();
        if (config.CertificadoAvisoDias is < 1 or > 365 || config.SriPendienteHoras is < 1 or > 720 || config.RetencionPlazoDias is < 1 or > 90)
            throw new ArgumentOutOfRangeException(nameof(config), "Los umbrales de alerta están fuera del rango permitido.");
        var entity = await db.EmpresaAlertaConfiguraciones.SingleOrDefaultAsync(x => x.EmpresaId == empresaId, cancellationToken);
        if (entity is null)
        {
            entity = new EmpresaAlertaConfiguracionEntity { EmpresaId = empresaId };
            db.EmpresaAlertaConfiguraciones.Add(entity);
        }
        entity.CertificadoAvisoDias = config.CertificadoAvisoDias;
        entity.SriPendienteHoras = config.SriPendienteHoras;
        entity.RetencionPlazoDias = config.RetencionPlazoDias;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private Guid RequireCurrentEmpresa()
    {
        if (!tenant.EmpresaId.HasValue || tenant.EmpresaId.Value == Guid.Empty)
            throw new InvalidOperationException("No hay una empresa activa válida en la sesión.");
        return tenant.EmpresaId.Value;
    }

    private void EnsureEmpresa(Guid empresaId)
    {
        if (empresaId == Guid.Empty || (!tenant.IsSystemContext && tenant.EmpresaId != empresaId))
            throw new UnauthorizedAccessException("La evaluación de alertas solo está permitida para la empresa activa.");
    }
}
