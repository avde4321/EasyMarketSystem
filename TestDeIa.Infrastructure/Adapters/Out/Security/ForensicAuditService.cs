using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Modules.Security.Ports.Out;
using TestDeIa.Application.Common;
using TestDeIa.Domain.Modules.Security;
using TestDeIa.Domain.Modules.Caja.Entities;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Auditoria;
using TestDeIa.Shared.Responses.Auditoria;
using TestDeIa.Shared.Responses.Contabilidad;
using TestDeIa.Shared.Security;

namespace TestDeIa.Infrastructure.Adapters.Out.Security;

public sealed class ForensicAuditService(
    TestDeIaDbContext db,
    ICurrentUserAccessor currentUser,
    IPasswordHashService passwordHashService,
    Microsoft.AspNetCore.Http.IHttpContextAccessor? httpContextAccessor = null)
{
    public async Task<AuditoriaConfiguracionResponse> GetConfigurationAsync(CancellationToken ct)
    {
        var companyId = currentUser.GetRequiredEmpresaId();
        var userId = currentUser.GetRequiredUserId();
        var config = await db.EmpresaAuditoriaConfiguraciones.AsNoTracking().SingleOrDefaultAsync(x => x.EmpresaId == companyId, ct);
        var hasPin = await db.EmpresaSupervisorPins.AsNoTracking().AnyAsync(x => x.EmpresaId == companyId && x.UsuarioSupervisorId == userId, ct);
        return new(config?.DescuentoMaximoSinAprobacion ?? 10m, config?.RequerirPinParaCambioPrecio ?? true,
            config?.RequerirPinParaAjusteInventario ?? true, config?.RequerirPinParaAnulacion ?? true, hasPin);
    }

    public async Task SaveConfigurationAsync(AuditoriaConfiguracionRequest request, CancellationToken ct)
    {
        if (request.DescuentoMaximoSinAprobacion is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(request), "El umbral de descuento debe estar entre 0 y 100.");
        var companyId = currentUser.GetRequiredEmpresaId();
        var config = await db.EmpresaAuditoriaConfiguraciones.SingleOrDefaultAsync(x => x.EmpresaId == companyId, ct);
        if (config is null)
        {
            config = new EmpresaAuditoriaConfiguracionEntity { EmpresaId = companyId };
            db.EmpresaAuditoriaConfiguraciones.Add(config);
        }
        config.DescuentoMaximoSinAprobacion = request.DescuentoMaximoSinAprobacion;
        config.RequerirPinParaCambioPrecio = request.RequerirPinParaCambioPrecio;
        config.RequerirPinParaAjusteInventario = request.RequerirPinParaAjusteInventario;
        config.RequerirPinParaAnulacion = request.RequerirPinParaAnulacion;
        config.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task CreateCurrentSupervisorPinAsync(string pin, CancellationToken ct)
    {
        var company = currentUser.GetRequiredEmpresaId();
        var user = currentUser.GetRequiredUserId();
        if (await db.EmpresaSupervisorPins.AnyAsync(x => x.EmpresaId == company && x.UsuarioSupervisorId == user, ct))
            throw new InvalidOperationException("Ya tienes un PIN configurado. Usa Actualizar PIN para reemplazarlo.");
        await SetCurrentSupervisorPinAsync(pin, ct);
    }

    public async Task SetCurrentSupervisorPinAsync(string pin, CancellationToken ct)
    {
        ValidatePinFormat(pin);
        var companyId = currentUser.GetRequiredEmpresaId();
        var userId = currentUser.GetRequiredUserId();
        if (!await UserCanApproveAsync(companyId, userId, ct))
            throw new UnauthorizedAccessException("El usuario no tiene permiso para ser supervisor de esta empresa.");
        var record = await db.EmpresaSupervisorPins.SingleOrDefaultAsync(x => x.EmpresaId == companyId && x.UsuarioSupervisorId == userId, ct);
        var now = DateTimeOffset.UtcNow;
        if (record is null)
        {
            db.EmpresaSupervisorPins.Add(new EmpresaSupervisorPinEntity
            {
                EmpresaId = companyId,
                UsuarioSupervisorId = userId,
                PinHash = passwordHashService.Hash(pin),
                CreadoAt = now,
                ActualizadoAt = now
            });
        }
        else
        {
            record.PinHash = passwordHashService.Hash(pin);
            record.ActualizadoAt = now;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ContextualPinRecipient>> GetPinRecipientsAsync(CancellationToken ct)
    {
        var company = currentUser.GetRequiredEmpresaId();
        if (!await UserCanApproveAsync(company, currentUser.GetRequiredUserId(), ct)) throw new UnauthorizedAccessException();
        return await db.SecurityUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IsActive && x.EmpresasAcceso.Any(link => link.EmpresaId == company && link.IsActive))
            .OrderBy(x => x.DisplayName).Select(x => new ContextualPinRecipient(x.Id, x.DisplayName)).ToListAsync(ct);
    }

    public async Task<ContextualPinResponse> CreateContextualPinAsync(CreateContextualPinRequest request, CancellationToken ct)
    {
        var company = currentUser.GetRequiredEmpresaId();
        var supervisor = currentUser.GetRequiredUserId();
        if (!await UserCanApproveAsync(company, supervisor, ct)) throw new UnauthorizedAccessException();
        ContextualPinPolicy.ValidateIssue(request);
        if (!await db.SecurityUsers.IgnoreQueryFilters().AsNoTracking().AnyAsync(x => x.Id == request.RecipientId && x.IsActive &&
            x.EmpresasAcceso.Any(link => link.EmpresaId == company && link.IsActive), ct))
            throw new ArgumentException("El destinatario no pertenece a la empresa activa.");
        var now = DateTimeOffset.UtcNow;
        var pin = new ContextualPinEntity { Id = Guid.NewGuid(), EmpresaId = company, SupervisorId = supervisor,
            RecipientId = request.RecipientId, Purpose = request.Purpose, PinHash = passwordHashService.Hash(request.Pin),
            CreatedAt = now, ExpiresAt = now.AddMinutes(request.DurationMinutes) };
        db.ContextualPins.Add(pin);
        await db.SaveChangesAsync(ct);
        var name = await db.SecurityUsers.IgnoreQueryFilters().Where(x => x.Id == supervisor).Select(x => x.DisplayName).SingleAsync(ct);
        return new(pin.Id, pin.Purpose, supervisor, name, pin.RecipientId, pin.ExpiresAt, "Vigente");
    }

    public async Task<IReadOnlyList<ContextualPinResponse>> GetContextualPinsAsync(string purpose, CancellationToken ct)
    {
        if (!ContextualPinPurpose.IsValid(purpose)) throw new ArgumentException("Propósito no válido.");
        var company = currentUser.GetRequiredEmpresaId();
        var recipient = currentUser.GetRequiredUserId();
        var now = DateTimeOffset.UtcNow;
        return await (from pin in db.ContextualPins.AsNoTracking()
            join user in db.SecurityUsers.IgnoreQueryFilters() on pin.SupervisorId equals user.Id
            where pin.EmpresaId == company && pin.RecipientId == recipient && pin.Purpose == purpose && pin.State == 0 && pin.ExpiresAt > now && user.IsActive
            select new ContextualPinResponse(pin.Id, pin.Purpose, pin.SupervisorId, user.DisplayName, pin.RecipientId, pin.ExpiresAt, "Vigente")).ToListAsync(ct);
    }

    public async Task RevokeContextualPinAsync(Guid id, CancellationToken ct)
    {
        var company = currentUser.GetRequiredEmpresaId();
        var supervisor = currentUser.GetRequiredUserId();
        var pin = await db.ContextualPins.SingleOrDefaultAsync(x => x.Id == id && x.EmpresaId == company && x.SupervisorId == supervisor, ct)
            ?? throw new UnauthorizedAccessException();
        if (pin.State != 0) throw new InvalidOperationException("El PIN ya no está vigente.");
        pin.State = 2;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ContextualPinResponse>> GetIssuedPinsAsync(CancellationToken ct)
    {
        var company = currentUser.GetRequiredEmpresaId();
        var supervisor = currentUser.GetRequiredUserId();
        var now = DateTimeOffset.UtcNow;
        var name = await db.SecurityUsers.IgnoreQueryFilters().Where(x => x.Id == supervisor).Select(x => x.DisplayName).SingleAsync(ct);
        var rows = await db.ContextualPins.AsNoTracking().Where(x => x.EmpresaId == company && x.SupervisorId == supervisor)
            .OrderByDescending(x => x.CreatedAt).Take(50).ToListAsync(ct);
        return rows.Select(x => new ContextualPinResponse(x.Id, x.Purpose, x.SupervisorId, name, x.RecipientId, x.ExpiresAt,
            x.State == 1 ? "Usado" : x.State == 2 ? "Revocado" : x.ExpiresAt <= now ? "Expirado" : "Vigente")).ToArray();
    }

    private async Task<(Guid SupervisorId, string Nombre)> ConsumeContextualPinAsync(AutorizarAccionRequest request, string purpose, CancellationToken ct)
    {
        ValidatePinFormat(request.Pin);
        var companyId = currentUser.GetRequiredEmpresaId();
        var recipient = currentUser.GetRequiredUserId();
        if (request.SupervisorUsuarioId == Guid.Empty || !await UserCanApproveAsync(companyId, request.SupervisorUsuarioId, ct))
            throw new UnauthorizedAccessException("El supervisor no tiene asignación y permiso activo en esta empresa.");
        var pin = await db.ContextualPins.SingleOrDefaultAsync(x => x.Id == request.PinId && x.EmpresaId == companyId &&
            x.RecipientId == recipient && x.SupervisorId == request.SupervisorUsuarioId && x.Purpose == purpose, ct);
        if (pin is null || !ContextualPinRules.IsUsable(companyId, recipient, request.SupervisorUsuarioId, purpose, DateTimeOffset.UtcNow,
            pin.EmpresaId, pin.RecipientId, pin.SupervisorId, pin.Purpose, pin.State, pin.ExpiresAt) || !passwordHashService.Verify(request.Pin, pin.PinHash).Succeeded)
            throw new UnauthorizedAccessException("PIN inválido, vencido, usado o no autorizado para esta acción.");
        // Saved with the business operation; State is an EF concurrency token.
        pin.State = 1;
        pin.UsedAt = DateTimeOffset.UtcNow;
        var name = await db.SecurityUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == request.SupervisorUsuarioId && x.IsActive)
            .Select(x => x.DisplayName)
            .SingleAsync(ct);
        return (request.SupervisorUsuarioId, name);
    }

    public async Task<IReadOnlyList<SupervisorResponse>> GetSupervisorsAsync(CancellationToken ct)
    {
        var companyId = currentUser.GetRequiredEmpresaId();
        return await db.SecurityUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.IsActive && user.EmpresasAcceso.Any(link => link.EmpresaId == companyId && link.IsActive)
                && user.UserRoles.Any(link => link.Role.IsActive && (link.Role.EmpresaId == null || link.Role.EmpresaId == companyId)
                    && link.Role.RolePermissions.Any(permission => permission.PermisoId == SecurityPermissions.SeguridadAprobarAcciones))
                && db.EmpresaSupervisorPins.IgnoreQueryFilters().Any(pin => pin.EmpresaId == companyId && pin.UsuarioSupervisorId == user.Id))
            .OrderBy(user => user.DisplayName)
            .Select(user => new SupervisorResponse(user.Id, user.DisplayName))
            .ToListAsync(ct);
    }

    public async Task RecordAsync(Guid authorizedBy, string action, string entity, Guid? entityId,
        object? before, object? after, string? ipAddress, CancellationToken ct)
    {
        await AddRecordToUnitOfWorkAsync(authorizedBy, action, entity, entityId, before, after, ipAddress, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddRecordToUnitOfWorkAsync(Guid authorizedBy, string action, string entity, Guid? entityId,
        object? before, object? after, string? ipAddress, CancellationToken ct)
    {
        var companyId = currentUser.GetRequiredEmpresaId();
        var executorId = currentUser.GetRequiredUserId();
        if (authorizedBy != executorId && !await UserCanApproveAsync(companyId, authorizedBy, ct))
            throw new UnauthorizedAccessException("El autorizador ya no tiene permisos activos en esta empresa.");
        db.AuditoriaForense.Add(new AuditoriaForenseEntity
        {
            Id = Guid.NewGuid(), EmpresaId = companyId, UsuarioEjecutorId = executorId, UsuarioAutorizadorId = authorizedBy,
            Accion = action, Entidad = entity, EntidadId = entityId,
            ValoresAntesJson = before is null ? null : JsonSerializer.Serialize(before),
            ValoresDespuesJson = after is null ? null : JsonSerializer.Serialize(after),
            DireccionIp = ipAddress ?? httpContextAccessor?.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            CorrelationId = httpContextAccessor?.HttpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("N"),
            FechaUtc = DateTimeOffset.UtcNow
        });
    }

    public async Task<decimal> GetDiscountApprovalThresholdAsync(CancellationToken ct) =>
        await db.EmpresaAuditoriaConfiguraciones.AsNoTracking()
            .Where(x => x.EmpresaId == currentUser.GetRequiredEmpresaId())
            .Select(x => (decimal?)x.DescuentoMaximoSinAprobacion).SingleOrDefaultAsync(ct) ?? 10m;

    public async Task<bool> RequiresSupervisorPinAsync(string action, CancellationToken ct)
    {
        var config = await db.EmpresaAuditoriaConfiguraciones.AsNoTracking()
            .SingleOrDefaultAsync(x => x.EmpresaId == currentUser.GetRequiredEmpresaId(), ct);
        return action switch
        {
            "CambioPrecio" => config?.RequerirPinParaCambioPrecio ?? true,
            "AjusteInventario" => config?.RequerirPinParaAjusteInventario ?? true,
            ContextualPinPurpose.AprobacionConteo => config?.RequerirPinParaAjusteInventario ?? true,
            "Anulacion" => config?.RequerirPinParaAnulacion ?? true,
            ContextualPinPurpose.Anulacion => config?.RequerirPinParaAnulacion ?? true,
            "DescuentoAlto" => true,
            _ => false
        };
    }

    public async Task<Guid> AuthorizeActionAsync(string action, AutorizarAccionRequest? authorization, CancellationToken ct)
    {
        if (!await RequiresSupervisorPinAsync(action, ct))
            return currentUser.GetRequiredUserId();
        if (authorization is null)
            throw new UnauthorizedAccessException("SUPERVISOR_PIN_REQUIRED: Esta acción requiere autorización de un supervisor mediante PIN.");
        var supervisor = await ConsumeContextualPinAsync(authorization, action, ct);
        return supervisor.SupervisorId;
    }

    public async Task<IReadOnlyList<AuditoriaForenseResponse>> GetAuditAsync(DateTimeOffset? from, DateTimeOffset? to,
        string? action, string? entity, int skip, int take, CancellationToken ct,
        Guid? documentId = null, Guid? userId = null, string? detail = null)
    {
        var companyId = currentUser.GetRequiredEmpresaId();
        skip = Math.Max(skip, 0);
        take = Math.Clamp(take, 1, 200);
        var query = db.AuditoriaForense.AsNoTracking().Where(x => x.EmpresaId == companyId);
        if (from.HasValue) query = query.Where(x => x.FechaUtc >= from.Value);
        if (to.HasValue) query = query.Where(x => x.FechaUtc < to.Value);
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(x => x.Accion == action);
        if (!string.IsNullOrWhiteSpace(entity)) query = query.Where(x => x.Entidad == entity);
        if (documentId.HasValue) query = query.Where(x => x.EntidadId == documentId.Value);
        if (userId.HasValue) query = query.Where(x => x.UsuarioEjecutorId == userId.Value || x.UsuarioAutorizadorId == userId.Value);
        if (!string.IsNullOrWhiteSpace(detail))
        {
            var term = detail.Trim();
            query = query.Where(x => (x.ValoresAntesJson != null && x.ValoresAntesJson.Contains(term)) ||
                (x.ValoresDespuesJson != null && x.ValoresDespuesJson.Contains(term)));
        }
        var events = await query.OrderByDescending(x => x.FechaUtc).ThenByDescending(x => x.Id)
            .Skip(skip).Take(take).ToListAsync(ct);
        if (events.Count == 0) return [];
        var userIds = events.SelectMany(x => new[] { x.UsuarioEjecutorId, x.UsuarioAutorizadorId }).Distinct().ToArray();
        var names = await db.SecurityUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(user => userIds.Contains(user.Id) && (user.EmpresaId == companyId ||
                user.EmpresasAcceso.Any(link => link.EmpresaId == companyId)))
            .Select(user => new { user.Id, user.DisplayName }).ToDictionaryAsync(user => user.Id, user => user.DisplayName, ct);
        return events.Select(item => new AuditoriaForenseResponse(item.Id, item.EmpresaId, item.UsuarioEjecutorId,
            names.GetValueOrDefault(item.UsuarioEjecutorId) ?? item.UsuarioEjecutorId.ToString("D"), item.UsuarioAutorizadorId,
            names.GetValueOrDefault(item.UsuarioAutorizadorId) ?? item.UsuarioAutorizadorId.ToString("D"), item.Accion,
            item.Entidad, item.EntidadId, item.ValoresAntesJson, item.ValoresDespuesJson, item.DireccionIp, item.FechaUtc)).ToArray();
    }

    public async Task<IReadOnlyList<EstudioContableEmpresaResponse>> GetAssignedCompaniesAsync(CancellationToken ct)
    {
        var userId = currentUser.GetRequiredUserId();
        var assignedIds = await db.SecurityUserEmpresas.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.SecurityUserId == userId && x.IsActive && x.SecurityUser.IsActive)
            .Select(x => x.EmpresaId).Distinct().ToListAsync(ct);
        if (assignedIds.Count == 0) return [];

        var companies = await db.EmpresasEmisoras.IgnoreQueryFilters().AsNoTracking()
            .Where(x => assignedIds.Contains(x.Id) && x.IsActive)
            .Select(x => new { x.Id, x.RazonSocial, x.Ruc }).ToListAsync(ct);
        var companyIds = companies.Select(x => x.Id).ToArray();
        var latestSriRows = await db.Facturas.IgnoreQueryFilters().AsNoTracking().Where(x => companyIds.Contains(x.EmpresaId))
            .GroupBy(x => x.EmpresaId)
            .Select(group => new { EmpresaId = group.Key, Estado = group.OrderByDescending(x => x.FechaEmision).Select(x => x.Estado).FirstOrDefault() })
            .ToListAsync(ct);
        var certificateRows = await db.CertificadosDigitalesEmpresa.IgnoreQueryFilters().AsNoTracking()
            .Where(x => companyIds.Contains(x.EmpresaId) && x.IsActive)
            .GroupBy(x => x.EmpresaId)
            .Select(group => new { EmpresaId = group.Key, FechaFinVigencia = group.Max(x => x.FechaFinVigencia) })
            .ToDictionaryAsync(x => x.EmpresaId, x => (DateTimeOffset?)x.FechaFinVigencia, ct);
        var closureRows = await db.CajaSesiones.IgnoreQueryFilters()
            .Where(x => companyIds.Contains(x.EmpresaId) && x.EstadoCaja != CajaEstado.Cerrada)
            .GroupBy(x => x.EmpresaId).Select(group => new { EmpresaId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(x => x.EmpresaId, x => x.Count, ct);
        var subscriptionRows = await db.SaasSuscripciones.IgnoreQueryFilters().AsNoTracking()
            .Where(x => companyIds.Contains(x.EmpresaId)).GroupBy(x => x.EmpresaId)
            .Select(group => new { EmpresaId = group.Key, Latest = group.OrderByDescending(x => x.FechaVencimiento)
                .Select(x => new { x.EstadoSuscripcion, x.FechaVencimiento }).FirstOrDefault() })
            .ToListAsync(ct);
        var latestSriByCompany = latestSriRows.ToDictionary(x => x.EmpresaId, x => (FacturaEstado?)x.Estado);
        var subscriptionByCompany = subscriptionRows.ToDictionary(x => x.EmpresaId, x => x.Latest);
        var result = new List<EstudioContableEmpresaResponse>(companies.Count);
        foreach (var company in companies)
        {
            latestSriByCompany.TryGetValue(company.Id, out var latestSri);
            certificateRows.TryGetValue(company.Id, out var certificateExpiry);
            closureRows.TryGetValue(company.Id, out var pendingClosures);
            subscriptionByCompany.TryGetValue(company.Id, out var subscription);
            result.Add(new(company.Id, company.RazonSocial, company.Ruc, latestSri?.ToString(), certificateExpiry,
                pendingClosures, subscription?.EstadoSuscripcion.ToString(), subscription?.FechaVencimiento));
        }
        return result;
    }

    private Task<bool> UserCanApproveAsync(Guid companyId, Guid userId, CancellationToken ct) =>
        db.SecurityUsers.IgnoreQueryFilters().AsNoTracking().AnyAsync(user => user.Id == userId && user.IsActive
            && user.EmpresasAcceso.Any(link => link.EmpresaId == companyId && link.IsActive)
            && user.UserRoles.Any(link => link.Role.IsActive && (link.Role.EmpresaId == null || link.Role.EmpresaId == companyId)
                && link.Role.RolePermissions.Any(permission => permission.PermisoId == SecurityPermissions.SeguridadAprobarAcciones)), ct);

    private static void ValidatePinFormat(string pin)
    {
        if (pin is null || pin.Length is < 6 or > 12 || pin.Any(character => character is < '0' or > '9'))
            throw new ArgumentException("El PIN debe contener de 6 a 12 dígitos numéricos.", nameof(pin));
    }
}
