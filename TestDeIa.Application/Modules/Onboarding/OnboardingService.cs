using TestDeIa.Application.Common;
using TestDeIa.Domain.Modules.Onboarding;
using TestDeIa.Shared.Responses.Onboarding;

namespace TestDeIa.Application.Modules.Onboarding;

public interface IOnboardingRepository
{
    Task<OnboardingFacts?> ReadFactsAsync(Guid empresaId, CancellationToken ct);
    Task<OnboardingPreference?> ReadPreferenceAsync(Guid empresaId, CancellationToken ct);
    Task SavePreferenceAsync(Guid empresaId, OnboardingPreference preference, Guid? actorId, CancellationToken ct);
}

public sealed record OnboardingPreference(bool OmitidoTemporalmente, DateTimeOffset? FechaOmitido,
    bool Completado, DateTimeOffset? FechaCompletado, string? UltimoPasoVisto);

public sealed class OnboardingService(IOnboardingRepository repository, ITenantContextAccessor tenant)
{
    private Guid EmpresaId => !tenant.IsPlatformOwner && tenant.EmpresaId is Guid id && id != Guid.Empty
        ? id : throw new UnauthorizedAccessException("Se requiere una empresa activa.");

    public async Task<OnboardingEstadoDto?> GetAsync(CancellationToken ct)
    {
        var id = EmpresaId;
        var facts = await repository.ReadFactsAsync(id, ct);
        if (facts is null) return null;
        var preference = await repository.ReadPreferenceAsync(id, ct);
        var steps = Evaluate(facts);
        var complete = steps.Where(x => !x.EsOpcional).All(x => x.Completado);
        if (complete && preference?.Completado != true)
        {
            preference = new(preference?.OmitidoTemporalmente ?? false, preference?.FechaOmitido, true,
                DateTimeOffset.UtcNow, preference?.UltimoPasoVisto);
            await repository.SavePreferenceAsync(id, preference, tenant.UserId, ct);
        }
        return new(steps, preference?.OmitidoTemporalmente ?? false, complete,
            complete ? preference?.FechaCompletado : null, preference?.UltimoPasoVisto);
    }

    public async Task<bool> MarkViewedAsync(string code, CancellationToken ct)
    {
        var id = EmpresaId;
        var facts = await repository.ReadFactsAsync(id, ct);
        if (facts is null || !Evaluate(facts).Any(x => x.Codigo == code)) return false;
        var old = await repository.ReadPreferenceAsync(id, ct);
        var complete = Evaluate(facts).Where(x => !x.EsOpcional).All(x => x.Completado);
        await repository.SavePreferenceAsync(id, new(old?.OmitidoTemporalmente ?? false, old?.FechaOmitido,
            complete, complete ? old?.FechaCompletado ?? DateTimeOffset.UtcNow : null, code), tenant.UserId, ct);
        return true;
    }

    public async Task<bool> SetVisibilityAsync(bool postpone, CancellationToken ct)
    {
        var id = EmpresaId;
        var facts = await repository.ReadFactsAsync(id, ct);
        if (facts is null) return false;
        var old = await repository.ReadPreferenceAsync(id, ct);
        var complete = Evaluate(facts).Where(x => !x.EsOpcional).All(x => x.Completado);
        var now = DateTimeOffset.UtcNow;
        await repository.SavePreferenceAsync(id, new(postpone, postpone ? now : null, complete,
            complete ? old?.FechaCompletado ?? now : null, old?.UltimoPasoVisto), tenant.UserId, ct);
        return true;
    }

    public static IReadOnlyList<OnboardingPasoDto> Evaluate(OnboardingFacts f) =>
    [
        new("fiscal", "Datos fiscales y logo", "Identifica tu empresa en los comprobantes.", false, f.DatosFiscales, "empresa", f.DatosFiscales ? (f.Logo ? "Datos fiscales y logo listos." : "Datos fiscales listos. Puedes añadir tu logo al RIDE.") : "Añade los datos fiscales y, si quieres, tu logo."),
        new("secuenciales", "Punto de emisión y secuenciales", "Mantén la numeración organizada por ambiente.", false, f.PuntoYSecuenciales, "empresa/numeracion", f.PuntoYSecuenciales ? "Numeración configurada." : "Si migras de otro facturador, verifica el último número utilizado antes de continuar."),
        new("firma", "Firma digital y ambiente SRI", "Prepara la firma para tus comprobantes electrónicos.", false, f.CertificadoVigente, "empresa/certificados", !f.CertificadoVigente ? "Cuando tengas tu firma .p12 a mano, súbela aquí." : f.CertificadoProximoAVencer ? "Tu firma está próxima a vencer; puedes renovarla aquí." : "Firma vigente configurada."),
        new("inventario", "Bodega y primer producto", "Prepara lo que vas a vender o prestar como servicio.", false, f.Inventario, "inventario/productos", f.Inventario ? "Bodega y producto disponibles." : "Puedes crear tu bodega y después tu primer producto o servicio."),
        new("canales", "Correo y WhatsApp", "Envía RIDE y XML a tus clientes desde el sistema.", true, f.CanalEnvio, "empresa/correo-smtp", f.CanalEnvio ? "Hay un canal configurado." : "Cuando quieras, configura correo o WhatsApp."),
        new("primera", "Primera prueba", "Comprueba tu flujo con una proforma o factura.", true, f.PrimerDocumento, "proformas", f.PrimerDocumento ? "Ya registraste tu primer documento." : "Puedes empezar con una proforma cuando te resulte cómodo.")
    ];
}
