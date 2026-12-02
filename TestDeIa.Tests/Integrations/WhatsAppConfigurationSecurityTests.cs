using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TestDeIa.Application.Common;
using TestDeIa.Infrastructure.Adapters.Out.Integraciones;
using TestDeIa.Infrastructure.Options;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Requests.Integraciones;

namespace TestDeIa.Tests.Integrations;

public sealed class WhatsAppConfigurationSecurityTests
{
    [Fact]
    public async Task ReadingLegacyTokenEncryptsItWithoutExposingOrTouchingAnotherCompany()
    {
        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = companyA, UserId = Guid.NewGuid() };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"whatsapp-legacy-{Guid.NewGuid():N}").Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        db.EmpresaConfiguracionServicios.AddRange(
            new EmpresaConfiguracionServiciosEntity { Id = Guid.NewGuid(), EmpresaId = companyA, WhatsAppApiToken = "legacy-token-company-a", CreatedAt = DateTimeOffset.UtcNow },
            new EmpresaConfiguracionServiciosEntity { Id = Guid.NewGuid(), EmpresaId = companyB, WhatsAppApiToken = "legacy-token-company-b", CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();

        var service = new WhatsAppConfiguracionService(db, tenant, new EphemeralDataProtectionProvider(),
            NullLogger<WhatsAppConfiguracionService>.Instance, Options.Create(new IntegracionesOptions()));
        var response = await service.ObtenerAsync();

        Assert.True(response!.TokenConfigurado);
        Assert.DoesNotContain("legacy-token", JsonSerializer.Serialize(response), StringComparison.Ordinal);
        var storedA = await db.EmpresaConfiguracionServicios.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.EmpresaId == companyA);
        var storedB = await db.EmpresaConfiguracionServicios.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.EmpresaId == companyB);
        Assert.StartsWith("dp:v1:", storedA.WhatsAppApiToken);
        Assert.Equal("legacy-token-company-b", storedB.WhatsAppApiToken);
    }

    [Fact]
    public async Task SaveEncryptsAndPreservesToken_AndOnlyChangesActiveCompany()
    {
        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = companyA, UserId = Guid.NewGuid(), IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"whatsapp-{Guid.NewGuid():N}").Options;
        var protector = new EphemeralDataProtectionProvider();

        await using var db = new TestDeIaDbContext(options, tenant);
        db.EmpresasEmisoras.AddRange(
            new EmpresaEmisoraEntity { Id = companyA, OwnerUserId = Guid.NewGuid(), Ruc = "0990000000001", RazonSocial = "Empresa A" },
            new EmpresaEmisoraEntity { Id = companyB, OwnerUserId = Guid.NewGuid(), Ruc = "0990000000002", RazonSocial = "Empresa B" });
        db.EmpresaConfiguracionServicios.Add(new EmpresaConfiguracionServiciosEntity
        {
            Id = Guid.NewGuid(), EmpresaId = companyB, WhatsAppApiToken = "token-B-original", WhatsAppPhoneId = "222", CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new WhatsAppConfiguracionService(db, tenant, protector, NullLogger<WhatsAppConfiguracionService>.Instance,
            Options.Create(new IntegracionesOptions()));
        const string secret = "EAA_secret_value_not_for_api";
        var result = await service.GuardarAsync(new WhatsAppConfiguracionRequest
        {
            AccessToken = secret,
            PhoneNumberId = "1234567890",
            BusinessAccountId = "9876543210",
            ComprobanteTemplateName = "easy_market_comprobante",
            RecordatorioPagoTemplateName = "easy_market_recordatorio_pago",
            Habilitado = false
        });

        Assert.True(result.TokenConfigurado);
        Assert.DoesNotContain(secret, JsonSerializer.Serialize(result), StringComparison.Ordinal);
        var encrypted = await db.EmpresaConfiguracionServicios.Where(x => x.EmpresaId == companyA).Select(x => x.WhatsAppApiToken).SingleAsync();
        Assert.StartsWith("dp:v1:", encrypted);
        Assert.DoesNotContain(secret, encrypted, StringComparison.Ordinal);

        await service.GuardarAsync(new WhatsAppConfiguracionRequest
        {
            AccessToken = "   ",
            PhoneNumberId = "1234567890",
            BusinessAccountId = "9876543210",
            ComprobanteTemplateName = "easy_market_comprobante",
            RecordatorioPagoTemplateName = "easy_market_recordatorio_pago",
            Habilitado = false
        });

        var afterUpdate = await db.EmpresaConfiguracionServicios.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(x => x.EmpresaId == companyA);
        var companyBConfig = await db.EmpresaConfiguracionServicios.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(x => x.EmpresaId == companyB);
        Assert.Equal(encrypted, afterUpdate.WhatsAppApiToken);
        Assert.Equal("token-B-original", companyBConfig.WhatsAppApiToken);
        Assert.Equal(companyA, afterUpdate.EmpresaId);
    }
}
