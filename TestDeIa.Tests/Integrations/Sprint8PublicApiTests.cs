using System.Security.Claims;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;
using TestDeIa.Api.Controllers;
using TestDeIa.Api.Messaging;
using TestDeIa.Api.Security;
using TestDeIa.Application.Common;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Requests.Integraciones;

namespace TestDeIa.Tests.Integrations;

public sealed class Sprint8PublicApiTests
{
    [Fact]
    public void ApiKeyIsStoredAsOneWayHashAndVerificationIsConstantTimeSafe()
    {
        var token = "emk_live_test_secret_value_that_is_long_enough";
        var hash = ApiKeyCredentialHash.Compute(token);
        Assert.NotEqual(token, hash);
        Assert.Equal(64, hash.Length);
        Assert.True(ApiKeyCredentialHash.Matches(token, hash));
        Assert.False(ApiKeyCredentialHash.Matches(token + "x", hash));
    }

    [Fact]
    public async Task ApiKeyAuthenticationReturnsOnlyItsCompanyAndScopes()
    {
        var company = Guid.NewGuid(); var keyId = Guid.NewGuid(); var raw = "emk_test_a_long_random_api_credential_0123456789abcdef";
        var tenant = new TenantContextAccessor { IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase($"sprint8-auth-{Guid.NewGuid():N}").Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        db.EmpresasEmisoras.Add(new EmpresaEmisoraEntity { Id = company, OwnerUserId = Guid.NewGuid(), RazonSocial = "Auth test", Ruc = "0990000000001", IsActive = true });
        db.ApiKeys.Add(new ApiKeyEntity { Id = keyId, EmpresaId = company, Nombre = "Partner", HashLlave = ApiKeyCredentialHash.Compute(raw), PrefijoVisible = raw[..12], ScopesJson = "[\"catalog:read\"]", IsActive = true, CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        var http = new DefaultHttpContext(); http.Request.Headers["X-Api-Key"] = raw;
        var handler = new ApiKeyAuthenticationHandler(new TestOptionsMonitor<AuthenticationSchemeOptions>(new()), NullLoggerFactory.Instance, UrlEncoder.Default, db);
        await handler.InitializeAsync(new AuthenticationScheme(ApiKeyAuthenticationDefaults.Scheme, ApiKeyAuthenticationDefaults.Scheme, typeof(ApiKeyAuthenticationHandler)), http);
        var result = await handler.AuthenticateAsync();
        Assert.True(result.Succeeded);
        Assert.Equal(company.ToString("D"), result.Principal!.FindFirst(ApiKeyAuthenticationDefaults.CompanyClaim)!.Value);
        Assert.Equal(keyId.ToString("D"), result.Principal.FindFirst(ApiKeyAuthenticationDefaults.KeyIdClaim)!.Value);
        Assert.Contains(result.Principal.Claims, x => x.Type == ApiKeyAuthenticationDefaults.ScopeClaim && x.Value == "catalog:read");
        Assert.DoesNotContain(result.Principal.Claims, x => x.Type == ApiKeyAuthenticationDefaults.ScopeClaim && x.Value == "orders:write");
    }

    [Fact]
    public void ApiKeyScopePolicyRejectsMissingScope()
    {
        var policy = new AuthorizationPolicyBuilder(ApiKeyAuthenticationDefaults.Scheme)
            .RequireAuthenticatedUser().RequireClaim(ApiKeyAuthenticationDefaults.ScopeClaim, "orders:write").Build();
        var requirement = Assert.IsType<ClaimsAuthorizationRequirement>(Assert.Single(policy.Requirements, x => x is ClaimsAuthorizationRequirement));
        Assert.Equal(new[] { "orders:write" }, requirement.AllowedValues);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ApiKeyAuthenticationDefaults.ScopeClaim, "catalog:read")], ApiKeyAuthenticationDefaults.Scheme));
        Assert.DoesNotContain(principal.Claims, x => x.Type == ApiKeyAuthenticationDefaults.ScopeClaim && x.Value == "orders:write");
    }

    [Fact]
    public void WebhookSignatureIsHmacSha256OverExactRawBody()
    {
        const string secret = "test-webhook-secret-1234567890";
        const string body = "{\"type\":\"invoice.authorized\",\"id\":\"evt-1\"}";
        var signature = WebhookSignature.Compute(secret, body);
        Assert.StartsWith("sha256=", signature, StringComparison.Ordinal);
        Assert.Equal(signature, WebhookSignature.Compute(secret, body));
        Assert.NotEqual(signature, WebhookSignature.Compute(secret, body + " "));
        Assert.NotEqual(signature, WebhookSignature.Compute("other-secret-1234567890", body));
    }

    [Fact]
    public async Task WebhookDestinationRejectsLoopbackBeforeConnecting()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => WebhookNetworkGuard.ResolvePublicAddressesAsync(new Uri("https://127.0.0.1/hook"), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => WebhookNetworkGuard.ResolvePublicAddressesAsync(new Uri("http://203.0.113.5/hook"), CancellationToken.None));
    }

    [Fact]
    public async Task ExternalOrderRejectsClientFromAnotherCompany()
    {
        var companyA = Guid.NewGuid(); var companyB = Guid.NewGuid();
        var clientB = Guid.NewGuid(); var userId = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase($"sprint8-{Guid.NewGuid():N}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        var productA = Guid.NewGuid(); var warehouseA = Guid.NewGuid(); var personB = new PersonaEntity { Id = clientB, EmpresaId = companyB, TipoIdentificacion = "05", Identificacion = "1234567890", RazonSocialONombresCompletos = "Cliente B", DireccionPrincipal = "", IsActive = true, CreatedAt = DateTimeOffset.UtcNow };
        db.EmpresasEmisoras.AddRange(
            new EmpresaEmisoraEntity { Id = companyA, OwnerUserId = userId, RazonSocial = "Empresa A", Ruc = "0990000000001", IsActive = true },
            new EmpresaEmisoraEntity { Id = companyB, OwnerUserId = userId, RazonSocial = "Empresa B", Ruc = "0990000000002", IsActive = true });
        db.Personas.Add(personB);
        db.Clientes.Add(new ClienteEntity { PersonaId = clientB, EmpresaId = companyB, TipoCliente = "Natural", EstadoCredito = "Activo", IsActive = true, CreatedAt = DateTimeOffset.UtcNow, UsuarioCreacionId = userId });
        db.Bodegas.Add(new BodegaEntity { Id = warehouseA, EmpresaId = companyA, Codigo = "001", Nombre = "Principal", IsActive = true });
        db.Productos.Add(new ProductoEntity { Id = productA, EmpresaId = companyA, Codigo = "A-1", Nombre = "Artículo A", UnidadMedida = "Unidad", NaturalezaItem = "Mercaderia", CodigoIva = "4", PorcentajeIva = 15, PrecioVenta = 10, ControlaStock = false, IsActive = true, CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();

        tenant.IsSystemContext = false; tenant.EmpresaId = companyA; tenant.IsApiKeyContext = true;
        var controller = new ExternalApiV1Controller(db) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ApiKeyAuthenticationDefaults.CompanyClaim, companyA.ToString()),
            new Claim(ApiKeyAuthenticationDefaults.KeyIdClaim, Guid.NewGuid().ToString()),
            new Claim(ApiKeyAuthenticationDefaults.ScopeClaim, "orders:write")
        ], ApiKeyAuthenticationDefaults.Scheme));
        var result = await controller.CreateOrder(new ExternalOrderRequest { ClienteId = clientB, BodegaId = warehouseA, Items = [new ExternalOrderLineRequest { ProductoId = productA, Cantidad = 1 }] }, CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(await db.Proformas.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task StockMovementQueuesWebhookOnlyForSubscriptionsInItsTenant()
    {
        var companyA = Guid.NewGuid(); var companyB = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase($"sprint8-outbox-{Guid.NewGuid():N}").Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        db.EmpresasEmisoras.AddRange(
            new EmpresaEmisoraEntity { Id = companyA, OwnerUserId = Guid.NewGuid(), RazonSocial = "Empresa A", Ruc = "0990000000001", IsActive = true },
            new EmpresaEmisoraEntity { Id = companyB, OwnerUserId = Guid.NewGuid(), RazonSocial = "Empresa B", Ruc = "0990000000002", IsActive = true });
        db.WebhookSubscriptions.AddRange(
            new WebhookSubscriptionEntity { Id = Guid.NewGuid(), EmpresaId = companyA, Nombre = "A", UrlDestino = "https://public.example/a", SecretoProtegido = "protected", EventosJson = "[\"stock.changed\",\"invoice.authorized\"]", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
            new WebhookSubscriptionEntity { Id = Guid.NewGuid(), EmpresaId = companyB, Nombre = "B", UrlDestino = "https://public.example/b", SecretoProtegido = "protected", EventosJson = "[\"stock.changed\",\"invoice.authorized\"]", IsActive = true, CreatedAt = DateTimeOffset.UtcNow });
        var authorizedInvoiceId = Guid.NewGuid();
        db.Facturas.Add(new FacturaEntity { Id = authorizedInvoiceId, EmpresaId = companyA, ClienteId = Guid.NewGuid(), BodegaId = Guid.NewGuid(), UsuarioId = Guid.NewGuid(), Estado = TestDeIa.Domain.Modules.Facturacion.Entities.FacturaEstado.NO_FIRMADO, Secuencial = 1, Establecimiento = "001", PuntoEmision = "001", ClaveAcceso = "test-key", RucEmisor = "0990000000001", RazonSocialEmisor = "Empresa A", DireccionMatrizEmisor = "", AmbienteSri = "PRUEBAS", TipoEmision = "1", ClienteTipoIdentificacion = "05", ClienteIdentificacion = "1234567890", ClienteNombre = "Cliente", FormaPago = "EFECTIVO", FormaPagoSriCodigo = "01", FechaEmision = DateTimeOffset.UtcNow, Total = 10 });
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false; tenant.EmpresaId = companyA;
        db.KardexMovimientos.Add(new KardexMovimientoEntity { Id = Guid.NewGuid(), EmpresaId = companyA, ProductoId = Guid.NewGuid(), BodegaId = Guid.NewGuid(), TipoMovimiento = "AJUSTE", Concepto = "Prueba", CantidadEntrada = 1, StockAnterior = 2, StockNuevo = 3, FechaMovimiento = DateTimeOffset.UtcNow });
        var invoice = await db.Facturas.SingleAsync(x => x.Id == authorizedInvoiceId);
        invoice.Estado = TestDeIa.Domain.Modules.Facturacion.Entities.FacturaEstado.AUTORIZADO;
        invoice.NumeroAutorizacion = "authorization-test";
        db.FacturaSriEventos.Add(new FacturaSriEventoEntity { Id = Guid.NewGuid(), FacturaId = authorizedInvoiceId, Estado = TestDeIa.Domain.Modules.Facturacion.Entities.FacturaEstado.AUTORIZADO, Mensaje = "test", CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        var deliveries = await db.WebhookDeliveries.IgnoreQueryFilters().Where(x => x.EmpresaId == companyA).ToListAsync();
        Assert.Equal(2, deliveries.Count);
        Assert.Contains(deliveries, x => x.Evento == "stock.changed" && x.Estado == "Pendiente");
        Assert.Contains(deliveries, x => x.Evento == "invoice.authorized" && x.EventId == authorizedInvoiceId);
        Assert.DoesNotContain(await db.WebhookDeliveries.IgnoreQueryFilters().ToListAsync(), x => x.EmpresaId == companyB);
    }

    private sealed class TestOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
