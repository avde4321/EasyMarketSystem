using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using TestDeIa.Shared.Security;
using TestDeIa.Application.Modules.Security.Models;
using TestDeIa.Api.Configuration;
using TestDeIa.Infrastructure.Adapters.Out.Security;

namespace TestDeIa.Tests.Security;

public sealed class SecurityHardeningTests
{
    private const string PrimarySecret = "Primary_Test_Key_For_SaaS_Hardening_2026_Change_Outside_Code";
    private const string SecondarySecret = "Secondary_Test_Key_For_SaaS_Hardening_2026_Keep_For_Rotation";

    [Fact]
    public void JwtGeneratorUsesPrimarySigningKeyAndSupportsRotation()
    {
        var configuration = BuildJwtConfiguration();
        var generator = new JwtSecurityTokenGenerator(configuration);

        var generated = generator.Generate(new AuthenticatedUser(
            Guid.NewGuid(),
            "admin",
            "Administrador",
            "9999999999",
            "admin@test.local",
            Guid.NewGuid(),
            ["Administrador"],
            ["usuarios.administrar"]));

        var token = new JwtSecurityTokenHandler().ReadJwtToken(generated.AccessToken);

        Assert.Equal("primary", token.Header.Kid);
        Assert.Contains(JwtSigningKeyResolver.ResolveSigningKeys(configuration), current => current.KeyId == "secondary");
    }

    [Fact]
    public void JwtValidationRejectsExpiredTokens()
    {
        var configuration = BuildJwtConfiguration();
        var primaryKey = JwtSigningKeyResolver.ResolvePrimarySigningKey(configuration);
        var handler = new JwtSecurityTokenHandler();
        var now = DateTime.UtcNow;
        var expiredToken = new JwtSecurityToken(
            issuer: "TestDeIa",
            audience: "TestDeIa.Client",
            claims: [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())],
            notBefore: now.AddMinutes(-30),
            expires: now.AddMinutes(-5),
            signingCredentials: new SigningCredentials(primaryKey.SecurityKey, SecurityAlgorithms.HmacSha256));
        expiredToken.Header[JwtHeaderParameterNames.Kid] = primaryKey.KeyId;

        var tokenText = handler.WriteToken(expiredToken);

        Assert.Throws<SecurityTokenExpiredException>(() =>
            handler.ValidateToken(tokenText, BuildStrictValidationParameters(configuration), out _));
    }

    [Fact]
    public void SuperAdministratorReceivesStandardErpPermissionsEvenWhenLegacyRoleLinksAreMissing()
    {
        var permissions = EfSecurityUserRepository.ResolvePermissions(
            [SecurityRoleNames.SuperAdministrador],
            Array.Empty<string>());

        Assert.Equal(SecurityPermissionCatalog.RoleMappings[SecurityRoleNames.SuperAdministrador].Count, permissions.Length);
        Assert.Contains(SecurityPermissions.DashboardView, permissions);
        Assert.Contains(SecurityPermissions.PosFacturar, permissions);
        Assert.Contains(SecurityPermissions.EmpresaConfigurar, permissions);
        Assert.Contains(SecurityPermissions.ReporteriaVentas, permissions);
    }

    [Fact]
    public void SuperAdministratorCanPassEveryErpPermissionPolicyWithoutChangingOtherRoles()
    {
        var owner = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, SecurityRoleNames.SuperAdministrador)], "test"));
        var tenantUser = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Role, SecurityRoleNames.Cajero),
                new Claim(SecurityClaimTypes.Permission, SecurityPermissions.PosFacturar)
            ], "test"));

        foreach (var policyPermissions in SecurityPolicyCatalog.Policies.Values)
        {
            Assert.Equal(
                !policyPermissions.Contains(SecurityPermissions.ProformasConvertir, StringComparer.OrdinalIgnoreCase),
                SecurityAuthorizationRules.HasAccessToAnyPermission(owner, policyPermissions));
        }

        Assert.False(SecurityAuthorizationRules.HasAccessToAnyPermission(
            tenantUser, [SecurityPermissions.InventarioBodegas]));
        Assert.True(SecurityAuthorizationRules.HasAccessToAnyPermission(
            tenantUser, [SecurityPermissions.PosFacturar]));
    }

    [Fact]
    public void OnlyCashierCanConvertProformasWhileAdvisorCanKeepCreatingThem()
    {
        var cashier = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Role, SecurityRoleNames.Cajero),
                new Claim(SecurityClaimTypes.Permission, SecurityPermissions.PosFacturar),
                new Claim(SecurityClaimTypes.Permission, SecurityPermissions.ProformasConvertir)
            ], "test"));
        var advisor = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Role, SecurityRoleNames.AsesorComercial),
                new Claim(SecurityClaimTypes.Permission, SecurityPermissions.InventarioStockConsultar),
                new Claim(SecurityClaimTypes.Permission, SecurityPermissions.ProformasConvertir)
            ], "test"));
        var owner = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, SecurityRoleNames.SuperAdministrador)], "test"));

        Assert.True(SecurityAuthorizationRules.CanConvertProforma(cashier));
        Assert.True(SecurityAuthorizationRules.HasAccessToAnyPermission(cashier, [SecurityPermissions.PosFacturar]));
        Assert.False(SecurityAuthorizationRules.CanConvertProforma(advisor));
        Assert.False(SecurityAuthorizationRules.CanConvertProforma(owner));
        Assert.DoesNotContain(SecurityPermissions.PosFacturar, SecurityPermissionCatalog.RoleMappings[SecurityRoleNames.AsesorComercial]);
        Assert.Contains(SecurityPermissions.InventarioStockConsultar, SecurityPermissionCatalog.RoleMappings[SecurityRoleNames.AsesorComercial]);
        Assert.Contains(SecurityPermissions.ProformasCrear, SecurityPermissionCatalog.RoleMappings[SecurityRoleNames.AsesorComercial]);
        Assert.Contains(SecurityPermissions.ProformasConsultar, SecurityPermissionCatalog.RoleMappings[SecurityRoleNames.AsesorComercial]);
        Assert.DoesNotContain(SecurityPermissions.ProformasConvertir, SecurityPermissionCatalog.RoleMappings[SecurityRoleNames.AsesorComercial]);
        Assert.DoesNotContain(SecurityPermissions.ProformasConvertir, SecurityPermissionCatalog.RoleMappings[SecurityRoleNames.SuperAdministrador]);
        Assert.False(SecurityAuthorizationRules.HasAccessToAnyPermission(advisor, [SecurityPermissions.PosFacturar]));
        Assert.True(SecurityAuthorizationRules.HasAccessToAnyPermission(advisor, [SecurityPermissions.InventarioStockConsultar]));

        var advisorWithOldPosClaim = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Role, SecurityRoleNames.AsesorComercial),
                new Claim(SecurityClaimTypes.Permission, SecurityPermissions.PosFacturar)
            ], "test"));
        Assert.False(SecurityAuthorizationRules.HasAccessToAnyPermission(advisorWithOldPosClaim, [SecurityPermissions.PosFacturar]));
        Assert.False(SecurityAuthorizationRules.HasAnyPermissionForClient(advisorWithOldPosClaim, [SecurityPermissions.PosFacturar]));
    }

    [Fact]
    public void TenantRolePermissionsApplyOnlyToTheSelectedCompany()
    {
        var empresaA = Guid.NewGuid();
        var empresaB = Guid.NewGuid();
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Role, "SupervisorVentas"),
                new Claim(SecurityClaimTypes.TenantPermission, $"{empresaA:D}|{SecurityPermissions.ProformasConvertir}"),
                new Claim(SecurityClaimTypes.ActiveEmpresaId, empresaA.ToString("D"))
            ], "test"));

        Assert.True(SecurityAuthorizationRules.CanConvertProforma(user));
        user.Identities.First().RemoveClaim(user.FindFirst(SecurityClaimTypes.ActiveEmpresaId)!);
        user.Identities.First().AddClaim(new Claim(SecurityClaimTypes.ActiveEmpresaId, empresaB.ToString("D")));
        Assert.False(SecurityAuthorizationRules.CanConvertProforma(user));
    }

    [Fact]
    public void NavigationGroupPoliciesShowOnlyGroupsWithAtLeastOneGrantedPermission()
    {
        var supplierOnly = UserWithPermission(SecurityPermissions.ProveedoresView);
        var purchaseOnly = UserWithPermission(SecurityPermissions.ComprasRegistrar);
        var inventoryOnly = UserWithPermission(SecurityPermissions.InventarioView);
        var posOnly = UserWithPermission(SecurityPermissions.PosFacturar);
        var sriOnly = UserWithPermission(SecurityPermissions.FacturacionMonitor);
        var securityOnly = UserWithPermission(SecurityPermissions.SeguridadUsuarios);

        Assert.True(CanSeeMenu(supplierOnly, SecurityPolicyNames.ComercialAccess));
        Assert.True(CanSeeMenu(supplierOnly, SecurityPolicyNames.MenuComercialAccess));
        Assert.False(CanSeeMenu(supplierOnly, SecurityPolicyNames.MenuComprasAccess));
        Assert.True(CanSeeMenu(purchaseOnly, SecurityPolicyNames.OperacionesAccess));
        Assert.True(CanSeeMenu(purchaseOnly, SecurityPolicyNames.MenuComprasAccess));
        Assert.False(CanSeeMenu(purchaseOnly, SecurityPolicyNames.MenuVentasCajaAccess));
        Assert.True(CanSeeMenu(inventoryOnly, SecurityPolicyNames.OperacionesAccess));
        Assert.False(CanSeeMenu(inventoryOnly, SecurityPolicyNames.MenuVentasCajaAccess));
        Assert.True(CanSeeMenu(posOnly, SecurityPolicyNames.ComercialAccess));
        Assert.True(CanSeeMenu(posOnly, SecurityPolicyNames.MenuComercialAccess));
        Assert.True(CanSeeMenu(posOnly, SecurityPolicyNames.MenuVentasCajaAccess));
        Assert.False(CanSeeMenu(sriOnly, SecurityPolicyNames.MenuConfiguracionAccess));
        Assert.True(CanSeeMenu(sriOnly, SecurityPolicyNames.FacturacionMonitor));
        Assert.True(CanSeeMenu(securityOnly, SecurityPolicyNames.UsuariosAdministrar));
        Assert.False(CanSeeMenu(securityOnly, SecurityPolicyNames.MenuConfiguracionAccess));
    }

    [Fact]
    public void SupplierEndpointsUseTheSamePermissionAsTheSupplierPageAndMenu()
    {
        var source = File.ReadAllText(GetRepositoryFile("TestDeIa.Api", "Controllers", "ProveedoresController.cs"));
        var page = File.ReadAllText(GetRepositoryFile("TestDeIa.Client", "Pages", "Proveedores.razor"));

        Assert.Contains($"[Authorize(Policy = SecurityPolicyNames.{nameof(SecurityPolicyNames.ProveedoresView)})]", source, StringComparison.Ordinal);
        Assert.Contains($"@attribute [Authorize(Policy = SecurityPolicyNames.{nameof(SecurityPolicyNames.ProveedoresView)})]", page, StringComparison.Ordinal);
    }

    private static ClaimsPrincipal UserWithPermission(string permission) => new(new ClaimsIdentity(
        [new Claim(SecurityClaimTypes.Permission, permission)], "test"));

    private static bool CanSeeMenu(ClaimsPrincipal user, string policyName) =>
        SecurityPolicyCatalog.Policies.TryGetValue(policyName, out var permissions) &&
        SecurityAuthorizationRules.HasAccessToAnyPermission(user, permissions);

    [Fact]
    public void LoginEndpointHasDedicatedRateLimitingPolicy()
    {
        var source = File.ReadAllText(GetRepositoryFile("TestDeIa.Api", "Controllers", "SecurityController.cs"));

        Assert.Contains("[HttpPost(\"login\")]", source, StringComparison.Ordinal);
        Assert.Contains($"[EnableRateLimiting(SecurityRateLimitPolicyNames.{nameof(SecurityRateLimitPolicyNames.Login)})]", source, StringComparison.Ordinal);
    }

    [Fact]
    public void JwtSecretKeyRequiresAtLeast256BitsAndCanUseCanonicalSetting()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:Jwt:SecretKey"] = new string('k', 32)
            })
            .Build();

        Assert.Single(JwtSigningKeyResolver.ResolveSigningKeys(configuration));
    }

    [Fact]
    public void JwtSigningFailsWhenSecretIsMissingOrWeak()
    {
        var missing = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var weak = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SecretKey"] = new string('x', 31) })
            .Build();

        Assert.Throws<InvalidOperationException>(() => JwtSigningKeyResolver.ResolveSigningKeys(missing));
        Assert.Throws<InvalidOperationException>(() => JwtSigningKeyResolver.ResolveSigningKeys(weak));
    }

    [Fact]
    public void DevelopmentCorsAllowsLoopbackOriginsOnly()
    {
        Assert.True(CorsPolicyConfiguration.IsLoopbackOrigin("http://localhost:5159"));
        Assert.True(CorsPolicyConfiguration.IsLoopbackOrigin("https://127.0.0.1:7031"));
        Assert.False(CorsPolicyConfiguration.IsLoopbackOrigin("https://easy-market.example"));
        Assert.False(CorsPolicyConfiguration.IsLoopbackOrigin("https://localhost.example"));
    }

    [Fact]
    public void LocalClientCorsAcceptsOnlyLoopbackOrigins()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:LocalClientOrigins:0"] = "http://127.0.0.1:8081",
            ["Cors:LocalClientOrigins:1"] = "http://localhost:8081"
        }).Build();
        Assert.Contains("http://127.0.0.1:8081", CorsPolicyConfiguration.GetLocalClientOrigins(configuration));
        var invalid = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:LocalClientOrigins:0"] = "http://example.com:8081"
        }).Build();
        Assert.Throws<InvalidOperationException>(() => CorsPolicyConfiguration.GetLocalClientOrigins(invalid));
    }

    [Fact]
    public void ProductionCorsRequiresExplicitHttpsOriginsWithoutWildcards()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = "https://app.easymarket.example"
            })
            .Build();

        Assert.Equal("https://app.easymarket.example", Assert.Single(CorsPolicyConfiguration.GetProductionOrigins(configuration)));

        var publicConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = "https://private.example",
                ["Cors:PublicOrigin"] = "https://easymarketsystem.com"
            }).Build();
        Assert.Contains("https://easymarketsystem.com", CorsPolicyConfiguration.GetProductionOrigins(publicConfiguration));

        var wildcard = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:AllowedOrigins:0"] = "https://*.example" })
            .Build();
        var http = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:AllowedOrigins:0"] = "http://app.example" })
            .Build();
        var missing = new ConfigurationBuilder().AddInMemoryCollection().Build();

        Assert.Throws<InvalidOperationException>(() => CorsPolicyConfiguration.GetProductionOrigins(wildcard));
        Assert.Throws<InvalidOperationException>(() => CorsPolicyConfiguration.GetProductionOrigins(http));
        Assert.Throws<InvalidOperationException>(() => CorsPolicyConfiguration.GetProductionOrigins(missing));
    }

    private static IConfiguration BuildJwtConfiguration()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:Jwt:Issuer"] = "TestDeIa",
                ["Security:Jwt:Audience"] = "TestDeIa.Client",
                ["Security:Jwt:ExpirationMinutes"] = "30",
                ["Security:Jwt:SigningKeys:0:KeyId"] = "primary",
                ["Security:Jwt:SigningKeys:0:Secret"] = PrimarySecret,
                ["Security:Jwt:SigningKeys:0:IsActive"] = "true",
                ["Security:Jwt:SigningKeys:1:KeyId"] = "secondary",
                ["Security:Jwt:SigningKeys:1:Secret"] = SecondarySecret,
                ["Security:Jwt:SigningKeys:1:IsActive"] = "true"
            })
            .Build();
    }

    private static TokenValidationParameters BuildStrictValidationParameters(IConfiguration configuration)
    {
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidIssuer = configuration["Security:Jwt:Issuer"],
            ValidAudience = configuration["Security:Jwt:Audience"],
            IssuerSigningKeys = JwtSigningKeyResolver.ResolveSigningKeys(configuration).Select(current => current.SecurityKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.Zero
        };
    }

    private static string GetRepositoryFile(params string[] relativeParts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TestDeIa.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine([directory!.FullName, .. relativeParts]);
    }
}

