using Microsoft.AspNetCore.Authorization;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Security;

internal static class AuthorizationPolicyRegistration
{
    internal static void Register(AuthorizationOptions options)
    {
        options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();

        foreach (var policy in SecurityPolicyCatalog.Policies)
        {
            var requiredPermissions = policy.Value
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            options.AddPolicy(policy.Key, builder =>
            {
                builder.RequireAuthenticatedUser();
                builder.RequireAssertion(context =>
                    SecurityAuthorizationRules.HasAccessToAnyPermission(context.User, requiredPermissions));
            });
        }

        // Estos datos operativos sensibles no se habilitan por permisos personalizados: solo
        // perfiles administrativos de empresa y gerencia pueden consultar trazas detalladas.
        options.AddPolicy(SecurityPolicyNames.DatosSensiblesEmpresa, builder => builder
            .RequireAuthenticatedUser()
            .RequireRole(SecurityRoleNames.Administrador, SecurityRoleNames.AdministradorSistema, SecurityRoleNames.AdministradorEmpresa, SecurityRoleNames.Gerente));

        options.AddPolicy("external-api-catalog-read", builder => builder
            .AddAuthenticationSchemes(ApiKeyAuthenticationDefaults.Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim(ApiKeyAuthenticationDefaults.ScopeClaim, "catalog:read"));
        options.AddPolicy("external-api-orders-write", builder => builder
            .AddAuthenticationSchemes(ApiKeyAuthenticationDefaults.Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim(ApiKeyAuthenticationDefaults.ScopeClaim, "orders:write"));
    }
}
