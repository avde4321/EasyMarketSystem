using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TestDeIa.Api.Configuration;
using TestDeIa.Api.Health;
using TestDeIa.Api.Middleware;
using TestDeIa.Api.Reporting;
using TestDeIa.Api.Security;
using TestDeIa.Application;
using TestDeIa.Infrastructure;
using TestDeIa.Infrastructure.Adapters.Out.Security;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Shared.Security;

if (args.Contains("--reset-saas-superadmin", StringComparer.OrdinalIgnoreCase))
{
    await TestDeIa.Api.Configuration.SaasSuperAdminPasswordReset.RunAsync();
    return;
}

var builder = WebApplication.CreateBuilder(args.Where(a => !string.Equals(a, "--deploy-dashboard-migration", StringComparison.OrdinalIgnoreCase)).ToArray());
if (args.Contains("--deploy-dashboard-migration", StringComparer.OrdinalIgnoreCase))
{
    // El instalador no debe emitir parámetros SQL ni configuración en los logs.
    builder.Logging.ClearProviders();
}

// SMTP and WhatsApp credentials use ASP.NET Core Data Protection. Keep the key ring outside
// ephemeral deployment folders in non-development environments and share it
// between instances that must decrypt the same tenant credentials.
var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing") &&
    string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    throw new InvalidOperationException(
        "Configure DataProtection:KeysPath with a persistent, access-restricted directory before starting outside Development.");
}

if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing") &&
    !Path.IsPathFullyQualified(dataProtectionKeysPath!))
{
    throw new InvalidOperationException(
        "DataProtection:KeysPath must be an absolute persistent directory outside Development.");
}

dataProtectionKeysPath ??= Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtection-Keys");
var dataProtectionKeysDirectory = new DirectoryInfo(Path.GetFullPath(dataProtectionKeysPath));
dataProtectionKeysDirectory.Create();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(dataProtectionKeysDirectory)
    .SetApplicationName("EasyMarketSystems");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
if (args.Contains("--deploy-dashboard-migration", StringComparer.OrdinalIgnoreCase))
{
    await using var installer = builder.Build();
    await using var scope = installer.Services.CreateAsyncScope();
    try
    {
        await TestDeIa.Api.Configuration.DashboardMigrationInstaller.RunAsync(
            scope.ServiceProvider.GetRequiredService<TestDeIaDbContext>(), builder.Configuration);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Migración del dashboard no completada ({ex.GetType().Name}). Revise permisos y estado SQL localmente.");
        Environment.ExitCode = 1;
    }
    return;
}
builder.Services.AddScoped<TemporalRangeFilter>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ContextualPinAttemptFilter>();
builder.Services.AddControllers(options =>
{
    options.Filters.AddService<TemporalRangeFilter>();
    options.Filters.AddService<ContextualPinAttemptFilter>();
});
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Production VPS topology: Nginx terminates HTTPS locally and forwards to loopback.
    // Do not trust arbitrary Internet-supplied X-Forwarded-* headers.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.KnownProxies.Add(IPAddress.Loopback);
});
builder.Services.AddSingleton<SimpleRidePdfRenderer>();
builder.Services.AddScoped<ProformaRidePdfService>();
builder.Services.AddOpenApi();
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<TestDeIa.Api.Messaging.CobranzaReminderWorker>();
}
if (args.Contains("--bootstrap-superadmin", StringComparer.OrdinalIgnoreCase))
{
    // Modo de instalación local: no arranca Kestrel ni ningún BackgroundService/SRI.
    builder.Services.AddApiComposition(builder.Configuration);
    await using var installer = builder.Build();
    await using var installScope = installer.Services.CreateAsyncScope();
    await installScope.ServiceProvider.GetRequiredService<TestDeIaDbContext>().Database.MigrateAsync();
    await installScope.ServiceProvider.GetRequiredService<SaasSuperAdminBootstrapper>().EnsureAsync(force: true,
        retirarCajeroId: builder.Configuration.GetValue<Guid?>("Saas:SuperAdminBootstrap:RetirarCajeroId"));
    return;
}
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("sqlserver");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(SecurityRateLimitPolicyNames.PublicRegistration, context =>
        RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5, Window = TimeSpan.FromHours(1), QueueLimit = 0, AutoReplenishment = true
        }));
    options.AddFixedWindowLimiter(SecurityRateLimitPolicyNames.Login, limiter =>
    {
        limiter.PermitLimit = builder.Configuration.GetValue("Security:RateLimiting:LoginPermitLimit", 5);
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
    options.AddFixedWindowLimiter(SecurityRateLimitPolicyNames.IntegracionMasiva, limiter =>
    {
        limiter.PermitLimit = builder.Configuration.GetValue("Security:RateLimiting:IntegracionMasivaPermitLimit", 20);
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
    options.AddPolicy("public-client-portal", context =>
        RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Security:RateLimiting:PublicPortalPermitLimit", 60),
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddFixedWindowLimiter(SecurityRateLimitPolicyNames.WebhookPago, limiter =>
    {
        limiter.PermitLimit = builder.Configuration.GetValue("Security:RateLimiting:WebhookPagoPermitLimit", 60);
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
    options.AddPolicy("external-api", context =>
    {
        var keyId = context.User.FindFirst(TestDeIa.Api.Security.ApiKeyAuthenticationDefaults.KeyIdClaim)?.Value;
        var partition = string.IsNullOrWhiteSpace(keyId) ? $"ip:{context.Connection.RemoteIpAddress}" : $"key:{keyId}";
        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Security:RateLimiting:ExternalApiPermitLimit", 120),
            Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
        });
    });
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var key = !string.IsNullOrWhiteSpace(userId)
            ? $"user:{userId}"
            : $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 240,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});
CorsPolicyConfiguration.Register(builder.Services, builder.Configuration, builder.Environment.IsDevelopment());

var jwtIssuer = builder.Configuration["Security:Jwt:Issuer"] ?? "TestDeIa";
var jwtAudience = builder.Configuration["Security:Jwt:Audience"] ?? "TestDeIa.Client";
var jwtSigningKeys = JwtSigningKeyResolver.ResolveSigningKeys(builder.Configuration);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKeys = jwtSigningKeys.Select(current => current.SecurityKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userIdValue = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdValue, out var userId))
                {
                    context.Fail("Token invalido.");
                    return;
                }

                var issuedAtValue = context.Principal?.FindFirst(JwtRegisteredClaimNames.Iat)?.Value;
                _ = long.TryParse(issuedAtValue, out var issuedAtUnix);
                var issuedAt = issuedAtUnix > 0
                    ? DateTimeOffset.FromUnixTimeSeconds(issuedAtUnix)
                    : DateTimeOffset.MinValue;

                var dbContext = context.HttpContext.RequestServices.GetRequiredService<TestDeIaDbContext>();
                var user = await dbContext.SecurityUsers
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(current => current.Id == userId, context.HttpContext.RequestAborted);

                if (user is null || !user.IsActive || user.BloqueadoManualmente)
                {
                    context.Fail("La sesion ya no es valida para este usuario.");
                    return;
                }

                if (user.BloqueadoHasta.HasValue && user.BloqueadoHasta.Value > DateTimeOffset.UtcNow)
                {
                    context.Fail("La cuenta se encuentra bloqueada temporalmente.");
                    return;
                }

                if (user.TokensInvalidosDesde.HasValue && issuedAt <= user.TokensInvalidosDesde.Value)
                {
                    context.Fail("La sesion fue revocada. Inicia sesion nuevamente.");
                }
            }
        };
    });
builder.Services.AddAuthentication()
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TestDeIa.Api.Security.ApiKeyAuthenticationHandler>(TestDeIa.Api.Security.ApiKeyAuthenticationDefaults.Scheme, _ => { });

builder.Services.AddApiComposition(builder.Configuration);
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<TestDeIa.Api.Messaging.FacturacionWhatsAppNotifier>();
    builder.Services.AddHostedService<TestDeIa.Api.Messaging.WebhookDeliveryWorker>();
}

var app = builder.Build();

// Must run before HSTS/HTTPS redirection so the app recognizes TLS terminated by local Nginx.
app.UseForwardedHeaders();

if (!app.Environment.IsEnvironment("Testing"))
{
    await app.UseDatabaseInitializationAsync();
    await using var bootstrapScope = app.Services.CreateAsyncScope();
    await bootstrapScope.ServiceProvider.GetRequiredService<SaasSuperAdminBootstrapper>().EnsureAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseCors(CorsPolicyConfiguration.BlazorClientPolicy);
app.UseAuthentication();
app.UseRateLimiter();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseMiddleware<PlatformOwnerBoundaryMiddleware>();
app.UseMiddleware<RequireActiveSubscriptionMiddleware>();
app.UseMiddleware<SaaSQuotaExceptionMiddleware>();
app.UseMiddleware<ContextualPinConcurrencyMiddleware>();
app.UseMiddleware<DashboardQueueMiddleware>();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapHealthChecks("/api/ready").AllowAnonymous();
app.MapControllers();

app.Run();

public partial class Program { }
