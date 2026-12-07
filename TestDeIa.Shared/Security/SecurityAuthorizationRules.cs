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
}
