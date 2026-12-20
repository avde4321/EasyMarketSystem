using System.Security.Claims;

namespace TestDeIa.Shared.Security;

public static class SecurityAuthorizationRules
{
    public static bool CanConvertProforma(ClaimsPrincipal user) =>
        HasAccessToAnyPermission(user, [SecurityPermissions.ProformasConvertir]);

    public static bool HasAccessToAnyPermission(ClaimsPrincipal user, IEnumerable<string> permissions)
    {
        var requested = permissions.ToArray();
        if (user.IsInRole(SecurityRoleNames.SuperAdministrador) &&
            requested.All(permission => !string.Equals(permission, SecurityPermissions.ProformasConvertir, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (MustDenyAdvisorPos(user, requested))
        {
            return false;
        }

        if (requested.Any(permission =>
                !string.Equals(permission, SecurityPermissions.ProformasConvertir, StringComparison.OrdinalIgnoreCase) &&
                user.HasClaim(SecurityClaimTypes.Permission, permission)) ||
            (user.IsInRole(SecurityRoleNames.Cajero) &&
             requested.Contains(SecurityPermissions.ProformasConvertir, StringComparer.OrdinalIgnoreCase) &&
             user.HasClaim(SecurityClaimTypes.Permission, SecurityPermissions.ProformasConvertir)))
        {
            return true;
        }

        var activeEmpresaId = user.FindFirst(SecurityClaimTypes.ActiveEmpresaId)?.Value;
        if (!Guid.TryParse(activeEmpresaId, out var empresaId)) return false;

        return user.FindAll(SecurityClaimTypes.TenantPermission)
            .Select(claim => claim.Value.Split('|', 2))
            .Any(parts => parts.Length == 2 && Guid.TryParse(parts[0], out var scopeEmpresaId) &&
                scopeEmpresaId == empresaId && requested.Contains(parts[1], StringComparer.OrdinalIgnoreCase));
    }

    public static bool HasAnyPermissionForClient(ClaimsPrincipal user, IEnumerable<string> permissions)
    {
        var requested = permissions.ToArray();
        if (user.IsInRole(SecurityRoleNames.SuperAdministrador) &&
            requested.All(permission => !string.Equals(permission, SecurityPermissions.ProformasConvertir, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (MustDenyAdvisorPos(user, requested))
        {
            return false;
        }

        return requested.Any(permission =>
                !string.Equals(permission, SecurityPermissions.ProformasConvertir, StringComparison.OrdinalIgnoreCase) &&
                user.HasClaim(SecurityClaimTypes.Permission, permission)) ||
            (user.IsInRole(SecurityRoleNames.Cajero) &&
             requested.Contains(SecurityPermissions.ProformasConvertir, StringComparer.OrdinalIgnoreCase) &&
             user.HasClaim(SecurityClaimTypes.Permission, SecurityPermissions.ProformasConvertir)) ||
            user.FindAll(SecurityClaimTypes.TenantPermission)
                .Select(claim => claim.Value.Split('|', 2))
                .Any(parts => parts.Length == 2 && requested.Contains(parts[1], StringComparer.OrdinalIgnoreCase));
    }

    private static bool MustDenyAdvisorPos(ClaimsPrincipal user, IReadOnlyCollection<string> requested) =>
        requested.Contains(SecurityPermissions.PosFacturar, StringComparer.OrdinalIgnoreCase) &&
        requested.All(permission =>
            string.Equals(permission, SecurityPermissions.PosFacturar, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(permission, SecurityPermissions.CajaOperar, StringComparison.OrdinalIgnoreCase)) &&
        user.IsInRole(SecurityRoleNames.AsesorComercial) &&
        !user.IsInRole(SecurityRoleNames.Cajero) &&
        !user.IsInRole(SecurityRoleNames.Administrador) &&
        !user.IsInRole(SecurityRoleNames.AdministradorSistema) &&
        !user.IsInRole(SecurityRoleNames.AdministradorEmpresa);
}
