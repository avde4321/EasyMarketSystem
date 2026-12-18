using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Adapters.Out.Personas;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Security;

public sealed class LegacyAdminProfileTests
{
    [Fact]
    public async Task LegacyAdminIsEditableOnlyThroughItsLinkedSecurityUser()
    {
        var company = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = company, UserId = userId };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var personaId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        db.Personas.Add(new PersonaEntity { Id = personaId, EmpresaId = company, IsSystemRecord = true,
            TipoIdentificacion = "05", Identificacion = "ADMIN", RazonSocialONombresCompletos = "Administrador Sistema", DireccionPrincipal = "Sistema" });
        db.SecurityUsers.Add(new SecurityUserEntity { Id = userId, EmpresaId = company, PersonaId = personaId,
            UserName = "admin", NormalizedUserName = "ADMIN", Email = "admin@example.test", NormalizedEmail = "ADMIN@EXAMPLE.TEST" });
        db.SecurityUserEmpresas.Add(new SecurityUserEmpresaEntity { SecurityUserId = userId, EmpresaId = company, IsActive = true });
        await db.SaveChangesAsync();
        var repository = new EfPersonaRepository(db, tenant);
        Assert.Null(await repository.GetByIdAsync(personaId));
        Assert.Null(await repository.GetForSecurityUserAsync(Guid.NewGuid(), personaId));
        Assert.NotNull(await repository.GetForSecurityUserAsync(userId, personaId));
        Assert.Single(await repository.GetByIdsAsync([personaId]));
    }
}
