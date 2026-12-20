using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Catalogos.Ports.Out;
using TestDeIa.Application.Modules.Personas.Ports.Out;
using TestDeIa.Application.Modules.Security.Ports.In;
using TestDeIa.Application.Modules.Security.Ports.Out;
using TestDeIa.Domain.Modules.Personas.Entities;
using TestDeIa.Domain.Modules.Security.Entities;
using TestDeIa.Shared.Requests.Security;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Security;
using TestDeIa.Shared.Security;
using TestDeIa.Shared.Sri;

namespace TestDeIa.Application.Modules.Security.UseCases;

public sealed class SecurityManagementUseCase : ISecurityManagementUseCase
{
    private readonly ISecurityUserRepository securityUserRepository;
    private readonly IPersonaRepository personaRepository;
    private readonly IPasswordHashService passwordHashService;
    private readonly ICatalogoRepository catalogoRepository;
    private readonly IApplicationTransactionRunner transactionRunner;
    private readonly TestDeIa.Application.Modules.Saas.Ports.In.ISaaSQuotaValidationService quota;
    private readonly ITenantContextAccessor tenant;

    public SecurityManagementUseCase(
        ISecurityUserRepository securityUserRepository,
        IPersonaRepository personaRepository,
        IPasswordHashService passwordHashService,
        ICatalogoRepository catalogoRepository,
        IApplicationTransactionRunner transactionRunner,
        TestDeIa.Application.Modules.Saas.Ports.In.ISaaSQuotaValidationService quota,
        ITenantContextAccessor tenant)
    {
        this.securityUserRepository = securityUserRepository;
        this.personaRepository = personaRepository;
        this.passwordHashService = passwordHashService;
        this.catalogoRepository = catalogoRepository;
        this.transactionRunner = transactionRunner;
        this.quota = quota;
        this.tenant = tenant;
    }

    public async Task<PagedResultResponse<SecurityUserResponse>> GetUsersPagedAsync(string? term, int skip, int take, CancellationToken cancellationToken = default)
    {
        var page = await securityUserRepository.GetPagedAsync(term, skip, take, cancellationToken);
        var personaIds = page.Items.Select(user => user.PersonaId).Distinct().ToArray();
        var personas = await personaRepository.GetByIdsAsync(personaIds, cancellationToken);

        return new PagedResultResponse<SecurityUserResponse>
        {
            Items = page.Items.Select(user => MapUser(user, personas)).ToArray(),
            TotalCount = page.TotalCount,
            Skip = page.Skip,
            Take = page.Take
        };
    }

    public async Task<IReadOnlyCollection<SecurityRoleResponse>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var roles = await securityUserRepository.GetRolesAsync(cancellationToken);
        return roles
            .OrderBy(role => role.Name)
            .Select(MapRole)
            .ToArray();
    }

    public async Task<IReadOnlyCollection<SecurityRoleResponse>> GetManagedRolesAsync(CancellationToken cancellationToken = default)
    {
        var roles = await securityUserRepository.GetManagedRolesAsync(cancellationToken);
        return roles.OrderBy(role => role.Name).Select(MapRole).ToArray();
    }

    public Task<IReadOnlyCollection<SecurityPermissionDefinition>> GetRolePermissionCatalogAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyCollection<SecurityPermissionDefinition> permissions = SecurityPermissionCatalog.Definitions
            .Where(permission => permission.Id is not SecurityPermissions.CatalogosAdministrar and not SecurityPermissions.SeguridadUsuarios)
            .OrderBy(permission => permission.Module)
            .ThenBy(permission => permission.Description)
            .ToArray();
        return Task.FromResult(permissions);
    }

    public async Task<SecurityRoleResponse> CreateRoleAsync(SecurityRoleRequest request, CancellationToken cancellationToken = default)
    {
        var permissions = await ValidateRoleRequestAsync(request, cancellationToken);
        var existingNames = (await securityUserRepository.GetRolesAsync(cancellationToken))
            .Select(role => role.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (existingNames.Contains(request.Name.Trim()))
        {
            throw new InvalidOperationException("Ya existe un rol con ese nombre en esta empresa.");
        }

        return MapRole(await securityUserRepository.CreateRoleAsync(request.Name.Trim(), permissions, cancellationToken));
    }

    public async Task<SecurityRoleResponse?> UpdateRoleAsync(Guid id, SecurityRoleRequest request, CancellationToken cancellationToken = default)
    {
        var permissions = await ValidateRoleRequestAsync(request, cancellationToken);
        var existingNames = (await securityUserRepository.GetRolesAsync(cancellationToken))
            .Where(role => role.Id != id)
            .Select(role => role.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (existingNames.Contains(request.Name.Trim()))
        {
            throw new InvalidOperationException("Ya existe un rol con ese nombre en esta empresa.");
        }

        var role = await securityUserRepository.UpdateRoleAsync(id, request.Name.Trim(), permissions, cancellationToken);
        return role is null ? null : MapRole(role);
    }

    public Task<bool> SetRoleActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default) =>
        securityUserRepository.SetRoleActiveAsync(id, isActive, cancellationToken);

    private async Task<string[]> ValidateRoleRequestAsync(SecurityRoleRequest request, CancellationToken cancellationToken)
    {
        if (!tenant.EmpresaId.HasValue || tenant.EmpresaId.Value == Guid.Empty)
        {
            throw new InvalidOperationException("Selecciona una empresa para administrar sus perfiles.");
        }

        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length is < 3 or > 80)
        {
            throw new InvalidOperationException("El nombre del perfil debe tener entre 3 y 80 caracteres.");
        }

        if (SecurityPermissionCatalog.RoleMappings.Keys.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Ese nombre está reservado para un perfil estándar.");
        }

        var allowedPermissions = (await GetRolePermissionCatalogAsync(cancellationToken))
            .Select(permission => permission.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var permissions = (request.Permissions ?? [])
            .Where(permission => !string.IsNullOrWhiteSpace(permission))
            .Select(permission => permission.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (permissions.Any(permission => !allowedPermissions.Contains(permission)))
        {
            throw new InvalidOperationException("El perfil contiene permisos no disponibles o protegidos.");
        }

        return permissions;
    }

    private static SecurityRoleResponse MapRole(SecurityRole role) => new()
    {
        Id = role.Id,
        Name = role.Name,
        EmpresaId = role.EmpresaId,
        IsSystem = !role.EmpresaId.HasValue,
        IsActive = role.IsActive,
        Permissions = role.Permissions
    };

    public async Task<PagedResultResponse<SecurityAuditLogResponse>> GetAuditLogsPagedAsync(string? term, int skip, int take, CancellationToken cancellationToken = default)
    {
        var page = await securityUserRepository.GetAuditLogsPagedAsync(term, skip, take, cancellationToken);

        return new PagedResultResponse<SecurityAuditLogResponse>
        {
            Items = page.Items.Select(current => new SecurityAuditLogResponse
            {
                Id = current.Id,
                UsuarioId = current.UsuarioId,
                UserName = current.UserName,
                DisplayName = current.DisplayName,
                FechaEvento = current.FechaEvento,
                TipoEvento = current.TipoEvento.ToString(),
                DireccionIp = current.DireccionIp,
                Detalles = current.Detalles
            }).ToArray(),
            TotalCount = page.TotalCount,
            Skip = page.Skip,
            Take = page.Take
        };
    }

    public async Task<SecurityUserResponse> CreateUserAsync(SecurityUserRequest request, CancellationToken cancellationToken = default)
        => await transactionRunner.ExecuteAsync(() => CreateUserCoreAsync(request, cancellationToken), cancellationToken);

    private async Task<SecurityUserResponse> CreateUserCoreAsync(SecurityUserRequest request, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaId ?? throw new InvalidOperationException("Seleccione una empresa para crear el usuario.");
        await quota.BloquearCuotaAsync(empresaId, cancellationToken);
        await quota.CanCrearUsuarioAsync(empresaId, cancellationToken);
        await ValidateCatalogValuesAsync(request, cancellationToken);
        var tipoIdentificacion = SriCatalogCodes.NormalizeTipoIdentificacionCode(request.TipoIdentificacion)
            ?? throw new InvalidOperationException("El tipo de identificacion del usuario no coincide con el catalogo parametrizado.");
        EcuadorIdentificationValidator.EnsureValid(tipoIdentificacion, request.Identificacion, "el usuario");
        ValidateRequest(request, true);

        var persona = await personaRepository.FindByIdentificacionAsync(request.Identificacion, cancellationToken);
        if (persona is not null)
        {
            var existingUser = await securityUserRepository.GetByPersonaIdAsync(persona.Id, cancellationToken: cancellationToken);
            if (existingUser is not null)
            {
                throw new InvalidOperationException("La persona ya tiene un usuario asignado. Puedes editarlo desde la lista.");
            }

            persona = await personaRepository.UpdateAsync(BuildPersona(persona.Id, persona.CreatedAt, request), cancellationToken)
                ?? throw new InvalidOperationException("No se pudo actualizar la persona base del usuario.");
        }
        else
        {
            persona = await personaRepository.CreateAsync(BuildPersona(Guid.NewGuid(), DateTimeOffset.UtcNow, request), cancellationToken);
        }

        if (await securityUserRepository.ExistsByUserNameAsync(request.UserName.Trim(), cancellationToken: cancellationToken))
        {
            throw new InvalidOperationException("Ya existe un usuario con ese nombre.");
        }

        await ValidateRolesAsync(request.Roles, cancellationToken);

        var user = new SecurityUser(
            Guid.NewGuid(),
            Guid.Empty,
            persona.Id,
            persona.Identificacion,
            request.UserName.Trim(),
            persona.RazonSocialONombresCompletos,
            persona.CorreoElectronicoPrincipal!.Trim(),
            passwordHashService.Hash(request.Password!.Trim()),
            request.Roles.Select(role => role.Trim()).ToArray(),
            [],
            [],
            persona.RolesPersona.Concat(["Usuario"]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            request.IsActive,
            DateTimeOffset.UtcNow,
            0,
            null,
            null,
            false,
            null);

        var created = await securityUserRepository.CreateAsync(user, cancellationToken);
        await ConfigureSupervisorAsync(created.Id, request.Roles, request.SupervisorPin, cancellationToken);
        return MapUser(created, [persona]);
    }

    public async Task<SecurityUserResponse?> UpdateUserAsync(Guid id, SecurityUserRequest request, CancellationToken cancellationToken = default)
        => await transactionRunner.ExecuteAsync(() => UpdateUserCoreAsync(id, request, cancellationToken), cancellationToken);

    private async Task<SecurityUserResponse?> UpdateUserCoreAsync(Guid id, SecurityUserRequest request, CancellationToken cancellationToken)
    {
        EnsureNotSelf(id);
        var current = await securityUserRepository.GetByIdAsync(id, cancellationToken);
        if (current is null) return null;
        var currentPersona = await personaRepository.GetForSecurityUserAsync(id, current.PersonaId, cancellationToken)
            ?? throw new InvalidOperationException("Esta cuenta tiene datos internos protegidos. Usa Perfil para gestionar sus roles y PIN.");

        if (currentPersona.Id == Guid.Parse("33333333-3333-3333-3333-333333333333") &&
            (request.TipoIdentificacion != currentPersona.TipoIdentificacion || request.Identificacion.Trim() != currentPersona.Identificacion))
            throw new InvalidOperationException("La identidad interna del administrador no se puede reemplazar desde esta pantalla.");
        // Public onboarding creates a provisional internal identity, not an SRI document.
        // Only preserve the existing value; changing it requires a valid catalog document.
        var keepsInternalIdentity = (currentPersona.TipoIdentificacion == "00" || currentPersona.Id == Guid.Parse("33333333-3333-3333-3333-333333333333"))
            && request.TipoIdentificacion.Trim() == currentPersona.TipoIdentificacion
            && string.Equals(currentPersona.Identificacion, request.Identificacion.Trim(), StringComparison.Ordinal);
        if (!keepsInternalIdentity)
        {
            await ValidateCatalogValuesAsync(request, cancellationToken);
            var tipoIdentificacion = SriCatalogCodes.NormalizeTipoIdentificacionCode(request.TipoIdentificacion)
                ?? throw new InvalidOperationException("El tipo de identificacion del usuario no coincide con el catalogo parametrizado.");
            EcuadorIdentificationValidator.EnsureValid(tipoIdentificacion, request.Identificacion, "el usuario");
        }
        ValidateRequest(request, false);

        foreach (var empresaId in current.EmpresasAcceso.Select(x => x.EmpresaId).Append(current.EmpresaId).Distinct().Order())
            await quota.BloquearCuotaAsync(empresaId, cancellationToken);

        if (await securityUserRepository.ExistsByUserNameAsync(request.UserName.Trim(), id, cancellationToken))
        {
            throw new InvalidOperationException("Ya existe un usuario con ese nombre.");
        }

        var existingPersona = await personaRepository.FindByIdentificacionAsync(request.Identificacion, cancellationToken);
        if (existingPersona is not null && existingPersona.Id != current.PersonaId)
        {
            throw new InvalidOperationException("La identificacion pertenece a otra persona. Usa esa persona para agregar el rol de usuario.");
        }

        var edited = BuildPersona(currentPersona.Id, currentPersona.CreatedAt, request);
        // El mantenimiento de acceso no debe borrar datos de persona que el formulario no edita.
        var preserved = new Persona(edited.Id, edited.TipoIdentificacion, edited.Identificacion,
            edited.RazonSocialONombresCompletos, currentPersona.NombreComercial, edited.DireccionPrincipal,
            edited.TelefonoCelular, edited.CorreoElectronicoPrincipal, currentPersona.FechaNacimiento,
            currentPersona.Genero, currentPersona.EsPersonaJuridica, currentPersona.EsEmpresa,
            currentPersona.RolesPersona, edited.IsActive, currentPersona.CreatedAt, edited.UpdatedAt,
            currentPersona.RegionCodigo, currentPersona.ProvinciaCodigo, currentPersona.CiudadCodigo, currentPersona.SectorCodigo);
        var updatedPersona = await personaRepository.UpdateForSecurityUserAsync(id, preserved, cancellationToken)
            ?? throw new InvalidOperationException("No se pudo actualizar la persona del usuario.");

        await ValidateRolesAsync(request.Roles, cancellationToken);

        var passwordHash = string.IsNullOrWhiteSpace(request.Password)
            ? current.PasswordHash
            : passwordHashService.Hash(request.Password.Trim());

        var user = new SecurityUser(
            current.Id,
            current.EmpresaId,
            current.PersonaId,
            updatedPersona.Identificacion,
            request.UserName.Trim(),
            updatedPersona.RazonSocialONombresCompletos,
            updatedPersona.CorreoElectronicoPrincipal!.Trim(),
            passwordHash,
            request.Roles.Select(role => role.Trim()).ToArray(),
            current.Permissions,
            current.EmpresasAcceso,
            updatedPersona.RolesPersona,
            request.IsActive,
            current.CreatedAt,
            current.IntentosFallidos,
            current.BloqueadoHasta,
            current.UltimoAcceso,
            current.BloqueadoManualmente,
            current.TokensInvalidosDesde);

        var updated = await securityUserRepository.UpdateAsync(user, cancellationToken);
        if (updated is not null) await ConfigureSupervisorAsync(updated.Id, request.Roles, request.SupervisorPin, cancellationToken);
        return updated is null ? null : MapUser(updated, [updatedPersona]);
    }

    public Task<SecurityUserResponse?> UpdatePerfilAsync(Guid id, UpdateUserPerfilRequest request, string? ipAddress, CancellationToken cancellationToken = default)
        => transactionRunner.ExecuteAsync(() => UpdatePerfilCoreAsync(id, request, ipAddress, cancellationToken), cancellationToken);

    private async Task<SecurityUserResponse?> UpdatePerfilCoreAsync(Guid id, UpdateUserPerfilRequest request, string? ipAddress, CancellationToken cancellationToken)
    {
        EnsureNotSelf(id);
        await ValidateRolesAsync(request.Roles, cancellationToken);

        var updated = await securityUserRepository.UpdatePerfilAsync(
            id,
            request.Roles.Select(role => role.Trim()).ToArray(),
            ipAddress,
            cancellationToken);

        if (updated is null)
        {
            return null;
        }

        await ConfigureSupervisorAsync(updated.Id, request.Roles, request.SupervisorPin, cancellationToken);

        var persona = await personaRepository.GetByIdAsync(updated.PersonaId, cancellationToken);
        return MapUser(updated, persona is null ? [] : [persona]);
    }

    private async Task ConfigureSupervisorAsync(Guid userId, IReadOnlyCollection<string> roles, string? pin, CancellationToken ct)
    {
        var isSupervisor = roles.Any(role => string.Equals(role.Trim(), SecurityRoleNames.Supervisor, StringComparison.OrdinalIgnoreCase));
        // Administrators and custom roles may also hold the approval permission.
        // The repository validates the effective permission and company membership.
        if (!isSupervisor && string.IsNullOrEmpty(pin)) return;
        if (pin is not null && (pin.Length is < 6 or > 12 || pin.Any(c => c is < '0' or > '9')))
            throw new InvalidOperationException("El PIN debe contener de 6 a 12 dígitos.");
        await securityUserRepository.ConfigureSupervisorPinAsync(userId, pin is null ? null : passwordHashService.Hash(pin), ct);
    }

    public async Task<SecurityUserResponse?> UpdateEstadoAsync(Guid id, UpdateUserEstadoRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        EnsureNotSelf(id);
        var estado = SecurityUserEstados.Normalize(request.Estado);
        if (string.IsNullOrWhiteSpace(estado))
        {
            throw new InvalidOperationException("El estado del usuario no es valido.");
        }

        var updated = await securityUserRepository.UpdateEstadoAsync(id, estado, ipAddress, cancellationToken);
        if (updated is null)
        {
            return null;
        }

        var persona = await personaRepository.GetByIdAsync(updated.PersonaId, cancellationToken);
        return MapUser(updated, persona is null ? [] : [persona]);
    }

    public async Task<SecurityUserResponse?> ResetPasswordAsync(Guid id, ResetPasswordRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        EnsureNotSelf(id);
        if (string.IsNullOrWhiteSpace(request.TemporaryPassword) || request.TemporaryPassword.Trim().Length < 6)
        {
            throw new InvalidOperationException("La clave temporal debe tener al menos 6 caracteres.");
        }

        var updated = await securityUserRepository.ResetPasswordAsync(
            id,
            passwordHashService.Hash(request.TemporaryPassword.Trim()),
            ipAddress,
            cancellationToken);

        if (updated is null)
        {
            return null;
        }

        var persona = await personaRepository.GetByIdAsync(updated.PersonaId, cancellationToken);
        return MapUser(updated, persona is null ? [] : [persona]);
    }

    public async Task<SecurityUserResponse?> UnlockUserAsync(Guid id, string? ipAddress, CancellationToken cancellationToken = default)
    {
        EnsureNotSelf(id);
        var updated = await securityUserRepository.UnlockUserAsync(id, ipAddress, cancellationToken);
        if (updated is null)
        {
            return null;
        }

        var persona = await personaRepository.GetByIdAsync(updated.PersonaId, cancellationToken);
        return MapUser(updated, persona is null ? [] : [persona]);
    }

    private void EnsureNotSelf(Guid id)
    {
        if (tenant.UserId == id)
            throw new InvalidOperationException("No puedes administrar tu propia cuenta desde Usuarios. Solicita el cambio a otro administrador autorizado.");
    }

    private async Task ValidateCatalogValuesAsync(SecurityUserRequest request, CancellationToken cancellationToken)
    {
        var tipoIdentificacion = SriCatalogCodes.NormalizeTipoIdentificacionCode(request.TipoIdentificacion);
        if (tipoIdentificacion is null ||
            !await catalogoRepository.ExistsActiveItemAsync("TIPO_IDENTIFICACION", tipoIdentificacion, cancellationToken))
        {
            throw new InvalidOperationException("El tipo de identificacion del usuario no coincide con el catalogo parametrizado.");
        }
    }

    private async Task ValidateRolesAsync(IReadOnlyCollection<string> roleNames, CancellationToken cancellationToken)
    {
        var activeRoleNames = (await securityUserRepository.GetRolesAsync(cancellationToken))
            .Where(role => role.IsActive)
            .Select(role => role.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (roleNames.Count == 0 || roleNames.Any(role => !activeRoleNames.Contains(role.Trim())))
        {
            throw new InvalidOperationException("Uno o varios roles seleccionados no estan disponibles.");
        }
    }

    private static Persona BuildPersona(Guid id, DateTimeOffset createdAt, SecurityUserRequest request)
    {
        var nombresCompletos = string.Join(' ', new[] { request.Nombres?.Trim(), request.Apellidos?.Trim() }
            .Where(value => !string.IsNullOrWhiteSpace(value)));

        return new Persona(
            id,
            SriCatalogCodes.NormalizeTipoIdentificacionCode(request.TipoIdentificacion) ?? request.TipoIdentificacion.Trim(),
            request.Identificacion.Trim(),
            nombresCompletos,
            null,
            NormalizeOptional(request.Direccion) ?? "Sin direccion registrada",
            NormalizeOptional(request.Telefono),
            NormalizeOptional(request.Email),
            null,
            null,
            false,
            false,
            [],
            request.IsActive,
            createdAt,
            DateTimeOffset.UtcNow);
    }

    private static void ValidateRequest(SecurityUserRequest request, bool requirePassword)
    {
        if (string.IsNullOrWhiteSpace(request.Nombres))
        {
            throw new InvalidOperationException("Los nombres o razon social son obligatorios.");
        }

        if (string.IsNullOrWhiteSpace(request.UserName))
        {
            throw new InvalidOperationException("El usuario es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(request.Email))
        {
            throw new InvalidOperationException("El correo es obligatorio para el usuario.");
        }

        if (requirePassword && string.IsNullOrWhiteSpace(request.Password))
        {
            throw new InvalidOperationException("La clave es obligatoria para crear el usuario.");
        }

        if (!string.IsNullOrWhiteSpace(request.Password) && request.Password.Trim().Length < 6)
        {
            throw new InvalidOperationException("La clave debe tener al menos 6 caracteres.");
        }
    }

    private static SecurityUserResponse MapUser(SecurityUser user, IReadOnlyCollection<Persona> personas)
    {
        var persona = personas.FirstOrDefault(current => current.Id == user.PersonaId);

        return new SecurityUserResponse
        {
            Id = user.Id,
            PersonaId = user.PersonaId,
            PersonaIdentificacion = persona?.Identificacion ?? user.UserName,
            PersonaNombre = persona?.RazonSocialONombresCompletos ?? user.DisplayName,
            PuedeEditarDatosPersonales = persona is not null,
            TipoIdentificacion = persona?.TipoIdentificacion ?? string.Empty,
            Telefono = persona?.TelefonoCelular,
            Direccion = persona?.DireccionPrincipal,
            IdentidadInterna = persona?.TipoIdentificacion == "00" || user.PersonaId == Guid.Parse("33333333-3333-3333-3333-333333333333"),
            UserName = user.UserName,
            DisplayName = user.DisplayName,
            Email = user.Email,
            Roles = user.Roles,
            Permissions = user.Permissions,
            RolesPersona = user.RolesPersona,
            RolPrincipal = user.Roles.FirstOrDefault() ?? "Sin rol",
            Estado = ResolveEstado(user),
            IsActive = user.IsActive,
            IsBlocked = user.BloqueadoManualmente || (user.BloqueadoHasta.HasValue && user.BloqueadoHasta.Value > DateTimeOffset.UtcNow),
            IsBlockedManually = user.BloqueadoManualmente,
            CreatedAt = user.CreatedAt,
            IntentosFallidos = user.IntentosFallidos,
            BloqueadoHasta = user.BloqueadoHasta,
            UltimoAcceso = user.UltimoAcceso
        };
    }

    private static string? NormalizeOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string ResolveEstado(SecurityUser user)
    {
        if (!user.IsActive)
        {
            return SecurityUserEstados.Inactivo;
        }

        if (user.BloqueadoManualmente || (user.BloqueadoHasta.HasValue && user.BloqueadoHasta.Value > DateTimeOffset.UtcNow))
        {
            return SecurityUserEstados.Bloqueado;
        }

        return SecurityUserEstados.Activo;
    }
}




