using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using System.Text;
using System.Text.Json;
using TestDeIa.Infrastructure.Adapters.Out.Cobranza;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Cobranza;

public sealed class CobranzaPersistenceTests
{
    [Fact]
    public async Task PortalRechazaTokenRevocadoVencidoYDeOtraEmpresa()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.NewGuid() };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        var protection = new EphemeralDataProtectionProvider();
        var service = new CobranzaService(db, tenant, protection, null!, null!, null!);
        var company = Guid.NewGuid();
        var client = Guid.NewGuid();
        var id = Guid.NewGuid();
        var expiry = DateTimeOffset.UtcNow.AddHours(1);
        var row = new PortalClienteTokenEntity { Id = id, EmpresaId = company, ClienteId = client, ExpiraAt = expiry, TokenProtegido = "unused" };
        db.PortalClienteTokens.Add(row);
        await db.SaveChangesAsync();
        string Token(Guid companyId, DateTimeOffset expires)
        {
            var json = JsonSerializer.Serialize(new { TokenId = id, EmpresaId = companyId, ClienteId = client, ExpiraAt = expires }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var protectedValue = protection.CreateProtector("EasyMarket.Cobranza.PortalCliente.Token.v1").Protect(json);
            return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(protectedValue));
        }
        var token = Token(company, expiry);
        Assert.NotNull(await service.ValidarTokenPublicoAsync(token, default));
        Assert.Null(await service.ValidarTokenPublicoAsync(Token(Guid.NewGuid(), expiry), default));
        Assert.Null(await service.ValidarTokenPublicoAsync(Token(company, DateTimeOffset.UtcNow.AddMinutes(-1)), default));
        row.RevocadoAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        Assert.Null(await service.ValidarTokenPublicoAsync(token, default));
    }

    [Fact]
    public async Task BitacoraEstaAisladaPorEmpresaYClaveDeIdempotenciaEsUnica()
    {
        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = companyA };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"cobranza-tenant-{Guid.NewGuid():N}").Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        db.CobranzaGestiones.AddRange(
            new CobranzaGestionEntity { EmpresaId = companyA, ClienteId = Guid.NewGuid(), FacturaId = Guid.NewGuid(), TipoGestion = "RecordatorioAutomatico", ClaveIdempotencia = "COBRANZA:A:20261209" },
            new CobranzaGestionEntity { EmpresaId = companyB, ClienteId = Guid.NewGuid(), FacturaId = Guid.NewGuid(), TipoGestion = "RecordatorioAutomatico", ClaveIdempotencia = "COBRANZA:B:20261209" });
        await db.SaveChangesAsync();

        var visible = await db.CobranzaGestiones.AsNoTracking().ToListAsync();
        Assert.Single(visible);
        Assert.Equal(companyA, visible[0].EmpresaId);

        var idempotencyIndex = db.Model.FindEntityType(typeof(CobranzaGestionEntity))!.GetIndexes()
            .Single(index => index.Properties.Select(property => property.Name).SequenceEqual([nameof(CobranzaGestionEntity.EmpresaId), nameof(CobranzaGestionEntity.ClaveIdempotencia)]));
        Assert.True(idempotencyIndex.IsUnique);
    }
}
