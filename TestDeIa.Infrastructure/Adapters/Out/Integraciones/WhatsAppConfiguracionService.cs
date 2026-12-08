using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Integraciones.Ports.In;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Options;
using TestDeIa.Shared.Requests.Integraciones;
using TestDeIa.Shared.Responses.Integraciones;

namespace TestDeIa.Infrastructure.Adapters.Out.Integraciones;

public sealed class WhatsAppConfiguracionService(
    TestDeIaDbContext db,
    ITenantContextAccessor tenant,
    IDataProtectionProvider protectionProvider,
    ILogger<WhatsAppConfiguracionService> logger,
    IOptions<IntegracionesOptions> integrationOptions) : IWhatsAppConfiguracionService
{
    private const string ProtectedPrefix = "dp:v1:";
    private readonly IDataProtector protector = protectionProvider.CreateProtector("EasyMarket.WhatsApp.CloudApiToken.v1");

    public async Task<WhatsAppConfiguracionResponse?> ObtenerAsync(CancellationToken cancellationToken = default)
    {
        var empresaId = GetEmpresaId();
        // El middleware de tenant valida pertenencia antes de llenar EmpresaId; este bypass conserva además un predicado obligatorio por empresa.
        var entity = await db.EmpresaConfiguracionServicios.IgnoreQueryFilters()
            .SingleOrDefaultAsync(current => current.EmpresaId == empresaId, cancellationToken);
        if (entity is null) return null;

        // Cifra credenciales antiguas al primer acceso, manteniendo el ámbito explícito del tenant activo.
        if (!string.IsNullOrWhiteSpace(entity.WhatsAppApiToken) && !entity.WhatsAppApiToken.StartsWith(ProtectedPrefix, StringComparison.Ordinal))
        {
            entity.WhatsAppApiToken = Protect(entity.WhatsAppApiToken.Trim());
            entity.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning("Se cifró una credencial WhatsApp heredada al consultar la configuración. EmpresaId={EmpresaId}", empresaId);
        }
        return Map(entity);
    }

    /// <summary>Lista solo las empresas propias o asignadas al usuario autenticado; luego limita las configuraciones a esos identificadores.</summary>
    public async Task<IReadOnlyCollection<WhatsAppConfiguracionResponse>> ObtenerAsignadasAsync(CancellationToken cancellationToken = default)
    {
        var userId = tenant.UserId
            ?? throw new UnauthorizedAccessException("Se requiere una sesión válida para consultar las empresas asignadas.");
        var platformOwner = tenant.IsPlatformOwner;

        var companies = await db.EmpresasEmisoras.IgnoreQueryFilters().AsNoTracking()
            .Where(company => company.OwnerUserId == userId ||
                (!platformOwner && db.SecurityUserEmpresas.IgnoreQueryFilters()
                    .Any(assignment => assignment.EmpresaId == company.Id && assignment.SecurityUserId == userId)))
            .OrderBy(company => company.RazonSocial)
            .Select(company => new { company.Id, company.RazonSocial, company.Ruc })
            .ToListAsync(cancellationToken);

        if (companies.Count == 0) return [];
        var companyIds = companies.Select(company => company.Id).ToArray();
        var settings = await db.EmpresaConfiguracionServicios.IgnoreQueryFilters().AsNoTracking()
            .Where(setting => companyIds.Contains(setting.EmpresaId))
            .ToDictionaryAsync(setting => setting.EmpresaId, cancellationToken);

        return companies.Select(company =>
        {
            var response = settings.TryGetValue(company.Id, out var setting)
                ? Map(setting)
                : new WhatsAppConfiguracionResponse { EmpresaId = company.Id };
            response.ConfiguracionRegistrada = settings.ContainsKey(company.Id);
            response.EmpresaNombre = company.RazonSocial;
            response.EmpresaRuc = company.Ruc;
            return response;
        }).ToArray();
    }

    public async Task<WhatsAppConfiguracionResponse> GuardarAsync(WhatsAppConfiguracionRequest request, CancellationToken cancellationToken = default)
    {
        var empresaId = GetEmpresaId();
        var phoneId = request.PhoneNumberId.Trim();
        var templateFactura = request.ComprobanteTemplateName.Trim();
        var templateRecordatorio = request.RecordatorioPagoTemplateName.Trim();
        if (request.Habilitado && (!Uri.TryCreate(integrationOptions.Value.WhatsApp.PublicDocumentBaseUrl, UriKind.Absolute, out var publicBase) || publicBase.Scheme != Uri.UriSchemeHttps || publicBase.IsLoopback))
            throw new InvalidOperationException("Antes de habilitar WhatsApp configura Integraciones:WhatsApp:PublicDocumentBaseUrl con la URL HTTPS pública de la API.");
        if (!phoneId.All(char.IsDigit)) throw new InvalidOperationException("El Phone Number ID debe contener solo dígitos.");
        if (!IsMetaTemplateName(templateFactura) || !IsMetaTemplateName(templateRecordatorio))
            throw new InvalidOperationException("Los nombres de plantilla deben usar únicamente minúsculas, números y guion bajo, según el nombre aprobado en Meta.");

        // Se omite el filtro global solo porque la consulta usa el EmpresaId validado del tenant activo de forma explícita.
        var entity = await db.EmpresaConfiguracionServicios.IgnoreQueryFilters()
            .SingleOrDefaultAsync(current => current.EmpresaId == empresaId, cancellationToken);
        var token = request.AccessToken?.Trim();
        if (!string.IsNullOrWhiteSpace(token))
        {
            if (token.Any(char.IsWhiteSpace)) throw new InvalidOperationException("El token de Meta no debe contener espacios ni saltos de línea.");
        }
        else if (entity is null || string.IsNullOrWhiteSpace(entity.WhatsAppApiToken))
        {
            throw new InvalidOperationException("Ingresa el token de acceso de WhatsApp Business para guardar la configuración.");
        }
        else if (!entity.WhatsAppApiToken.StartsWith(ProtectedPrefix, StringComparison.Ordinal))
        {
            entity.WhatsAppApiToken = Protect(entity.WhatsAppApiToken.Trim());
        }

        entity ??= new EmpresaConfiguracionServiciosEntity
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        if (request.Habilitado && !entity.WhatsAppHabilitado) entity.WhatsAppHabilitadoDesde = DateTimeOffset.UtcNow;
        if (!request.Habilitado) entity.WhatsAppHabilitadoDesde = null;
        entity.WhatsAppPhoneId = phoneId;
        // El número visible se obtiene de Meta durante la prueba; nunca se acepta como dato manipulable del formulario.
        entity.WhatsAppBusinessAccountId = string.IsNullOrWhiteSpace(request.BusinessAccountId) ? null : request.BusinessAccountId.Trim();
        entity.WhatsAppComprobanteTemplateName = templateFactura;
        entity.WhatsAppRecordatorioTemplateName = templateRecordatorio;
        entity.WhatsAppHabilitado = request.Habilitado;
        entity.WhatsAppEnviarComprobantesAutomaticamente = request.EnviarComprobantesAutomaticamente;
        entity.WhatsAppPermitirRecordatoriosCobro = request.PermitirRecordatoriosCobro;
        if (!string.IsNullOrWhiteSpace(token)) entity.WhatsAppApiToken = Protect(token);
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        if (db.Entry(entity).State == EntityState.Detached) db.EmpresaConfiguracionServicios.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Se actualizó la configuración WhatsApp de una empresa. EmpresaId={EmpresaId}, Habilitado={Enabled}, TokenReemplazado={TokenReplaced}", empresaId, entity.WhatsAppHabilitado, !string.IsNullOrWhiteSpace(token));
        return Map(entity);
    }

    private Guid GetEmpresaId() => tenant.EmpresaId is { } id && id != Guid.Empty
        ? id
        : throw new InvalidOperationException("Selecciona una empresa antes de configurar WhatsApp.");

    private string Protect(string token) => ProtectedPrefix + protector.Protect(token);

    private static bool IsMetaTemplateName(string value) =>
        value.Length > 0 && value.Length <= 100 && Regex.IsMatch(value, "^[a-z0-9_]+$", RegexOptions.CultureInvariant);

    private WhatsAppConfiguracionResponse Map(EmpresaConfiguracionServiciosEntity entity)
    {
        var hasToken = !string.IsNullOrWhiteSpace(entity.WhatsAppApiToken);
        return new WhatsAppConfiguracionResponse
        {
            EmpresaId = entity.EmpresaId,
            ConfiguracionRegistrada = true,
            PhoneNumberId = entity.WhatsAppPhoneId ?? string.Empty,
            DisplayPhoneNumber = entity.WhatsAppDisplayPhoneNumber,
            BusinessAccountId = entity.WhatsAppBusinessAccountId,
            ComprobanteTemplateName = entity.WhatsAppComprobanteTemplateName ?? "easy_market_comprobante",
            RecordatorioPagoTemplateName = entity.WhatsAppRecordatorioTemplateName ?? "easy_market_recordatorio_pago",
            Habilitado = entity.WhatsAppHabilitado,
            EnviarComprobantesAutomaticamente = entity.WhatsAppEnviarComprobantesAutomaticamente,
            PermitirRecordatoriosCobro = entity.WhatsAppPermitirRecordatoriosCobro,
            TokenConfigurado = hasToken,
            Actualizado = entity.UpdatedAt
        };
    }
}
