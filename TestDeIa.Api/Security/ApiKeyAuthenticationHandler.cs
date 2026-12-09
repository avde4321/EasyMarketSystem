using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TestDeIa.Infrastructure.Persistence;

namespace TestDeIa.Api.Security;

public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    TestDeIaDbContext db)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var values)) return AuthenticateResult.NoResult();
        var supplied = values.ToString().Trim();
        if (supplied.Length is < 40 or > 200) return AuthenticateResult.Fail("API key inválida.");

        var hash = ApiKeyCredentialHash.Compute(supplied);
        var record = await db.ApiKeys.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.HashLlave == hash && x.IsActive && x.EmpresaId != Guid.Empty && (!x.ExpiraAt.HasValue || x.ExpiraAt > DateTimeOffset.UtcNow))
            .Select(x => new { x.Id, x.EmpresaId, x.ScopesJson, x.HashLlave })
            .SingleOrDefaultAsync(Context.RequestAborted);
        if (record is null) return AuthenticateResult.Fail("API key inválida, revocada o expirada.");
        if (!await db.EmpresasEmisoras.IgnoreQueryFilters().AsNoTracking().AnyAsync(x => x.Id == record.EmpresaId && x.IsActive, Context.RequestAborted))
            return AuthenticateResult.Fail("La empresa asociada a la API key no está activa.");
        if (!ApiKeyCredentialHash.Matches(supplied, record.HashLlave)) return AuthenticateResult.Fail("API key inválida.");

        string[] scopes;
        try { scopes = System.Text.Json.JsonSerializer.Deserialize<string[]>(record.ScopesJson) ?? []; }
        catch (System.Text.Json.JsonException) { return AuthenticateResult.Fail("Los scopes de la API key no son válidos."); }
        var claims = new List<Claim>
        {
            new(ApiKeyAuthenticationDefaults.TenantClaim, "true"),
            new(ApiKeyAuthenticationDefaults.CompanyClaim, record.EmpresaId.ToString("D")),
            new(ApiKeyAuthenticationDefaults.KeyIdClaim, record.Id.ToString("D"))
        };
        claims.AddRange(scopes.Select(scope => new Claim(ApiKeyAuthenticationDefaults.ScopeClaim, scope)));
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
