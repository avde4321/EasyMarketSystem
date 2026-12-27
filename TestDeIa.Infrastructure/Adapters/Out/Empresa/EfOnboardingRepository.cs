using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using TestDeIa.Application.Modules.Onboarding;
using TestDeIa.Domain.Modules.Onboarding;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Infrastructure.Adapters.Out.Empresa;

public sealed class EfOnboardingRepository(TestDeIaDbContext db) : IOnboardingRepository
{
    public async Task<OnboardingFacts?> ReadFactsAsync(Guid empresaId, CancellationToken ct)
    {
        if (empresaId == Guid.Empty) throw new ArgumentException("Empresa requerida.", nameof(empresaId));
        var company = await db.EmpresasEmisoras.AsNoTracking().Where(x => x.Id == empresaId && x.IsActive)
            .Select(x => new { x.Ruc, x.RazonSocial, x.DireccionMatriz, x.AmbienteSri, TieneLogo = x.LogoRideContenido != null && x.LogoRideContenido.Length > 0 }).SingleOrDefaultAsync(ct);
        if (company is null) return null;
        var now = DateTimeOffset.UtcNow;
        var fiscal = company.Ruc.Length == 13 && company.Ruc.All(char.IsAsciiDigit) &&
            !string.IsNullOrWhiteSpace(company.RazonSocial) && !string.IsNullOrWhiteSpace(company.DireccionMatriz) &&
            company.AmbienteSri is "1" or "2";
        var numbers = db.FacturaSecuenciales.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.AmbienteSri == company.AmbienteSri);
        var point = await db.EmpresaPuntosEmision.AsNoTracking().AnyAsync(p => p.EmpresaEmisoraId == empresaId &&
            p.Establecimiento.Length == 3 && p.PuntoEmision.Length == 3 && numbers.Any(n =>
                n.Establecimiento == p.Establecimiento && n.PuntoEmision == p.PuntoEmision && n.CodigoDocumento == "01" && n.UltimoSecuencial >= 0 && n.UltimoSecuencial < 999999999), ct);
        var certificates = db.CertificadosDigitalesEmpresa.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.IsActive &&
            x.FechaInicioVigencia <= now && x.FechaFinVigencia > now);
        var cert = await certificates.AnyAsync(ct);
        var soon = await certificates.AnyAsync(x => x.FechaFinVigencia <= now.AddDays(30), ct);
        var inventory = await db.Bodegas.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId && x.IsActive, ct) &&
            await db.Productos.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId && x.IsActive, ct);
        var channel = await db.EmpresaSmtpConfiguraciones.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId && x.Habilitado &&
            x.Host != "" && x.CorreoRemitente != "" && (!x.RequiereAutenticacion || x.ContrasenaProtegida != null && x.ContrasenaProtegida != ""), ct) ||
            await db.EmpresaConfiguracionServicios.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId && x.WhatsAppHabilitado &&
                x.WhatsAppPhoneId != null && x.WhatsAppPhoneId != "" && x.WhatsAppApiToken != null && x.WhatsAppApiToken != "", ct);
        var document = await db.Proformas.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId, ct) ||
            await db.Facturas.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId, ct);
        return new(fiscal, point, cert, soon, inventory, channel, document, company.TieneLogo);
    }

    public async Task<OnboardingPreference?> ReadPreferenceAsync(Guid empresaId, CancellationToken ct)
    {
        if (empresaId == Guid.Empty) throw new ArgumentException("Empresa requerida.", nameof(empresaId));
        return await db.Set<EmpresaOnboardingEntity>().AsNoTracking().Where(x => x.EmpresaId == empresaId)
            .Select(x => new OnboardingPreference(x.OmitidoTemporalmente, x.FechaOmitido, x.Completado, x.FechaCompletado, x.UltimoPasoVisto)).SingleOrDefaultAsync(ct);
    }

    public async Task SavePreferenceAsync(Guid empresaId, OnboardingPreference preference, Guid? actorId, CancellationToken ct)
    {
        if (empresaId == Guid.Empty) throw new ArgumentException("Empresa requerida.", nameof(empresaId));
        var row = await db.Set<EmpresaOnboardingEntity>().SingleOrDefaultAsync(x => x.EmpresaId == empresaId, ct);
        if (row is null)
        {
            row = new EmpresaOnboardingEntity { EmpresaId = empresaId };
            db.Add(row);
        }
        row.OmitidoTemporalmente = preference.OmitidoTemporalmente;
        row.FechaOmitido = preference.FechaOmitido;
        row.Completado = preference.Completado;
        row.FechaCompletado = preference.FechaCompletado;
        row.UltimoPasoVisto = preference.UltimoPasoVisto;
        row.ActualizadoAt = DateTimeOffset.UtcNow;
        row.UsuarioActualizacionId = actorId;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (db.Entry(row).State == EntityState.Added && ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Otra sesión creó la preferencia de la misma empresa primero.
            db.Entry(row).State = EntityState.Detached;
            await SavePreferenceAsync(empresaId, preference, actorId, ct);
        }
    }
}
