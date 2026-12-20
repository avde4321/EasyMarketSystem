using Microsoft.AspNetCore.Authorization;
using TestDeIa.Shared.Security;

namespace TestDeIa.Client.Security;

internal static class AuthorizationPolicyRegistration
{
    internal static void Register(AuthorizationOptions options)
    {
        foreach (var policy in SecurityPolicyCatalog.Policies)
        {
            var requiredPermissions = policy.Value
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            options.AddPolicy(policy.Key, builder =>
            {
                builder.RequireAuthenticatedUser();
                builder.RequireAssertion(context =>
                    SecurityAuthorizationRules.HasAnyPermissionForClient(context.User, requiredPermissions));
            });
        }

        options.AddPolicy(SecurityPolicyNames.DatosSensiblesEmpresa, builder => builder
            .RequireAuthenticatedUser()
            .RequireRole(SecurityRoleNames.Administrador, SecurityRoleNames.AdministradorSistema, SecurityRoleNames.AdministradorEmpresa, SecurityRoleNames.Gerente));
    }
}
