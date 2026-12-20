using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Adapters.Out.Security;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Security;

namespace TestDeIa.Tests.Security;

public sealed class CompanyAdminBoundaryTests
{
    [Fact]
    public async Task AdministrativeEndpointsRejectOwnAccountAndAssignedRole()
    {
        var actor = Guid.NewGuid();
        var company = Guid.NewGuid();
        var role = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = company, UserId = actor };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        db.SecurityRoles.Add(new SecurityRoleEntity { Id = role, EmpresaId = company, Name = "Gestion", NormalizedName = "GESTION", IsActive = true });
        db.SecurityUserRoles.Add(new SecurityUserRoleEntity { UserId = actor, RoleId = role });
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        var repo = new EfSecurityUserRepository(db, tenant);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.UpdatePerfilAsync(actor, [], null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.UpdateEstadoAsync(actor, "Inactivo", null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ResetPasswordAsync(actor, "hash", null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.UnlockUserAsync(actor, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ConfigureSupervisorPinAsync(actor, "hash"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.UpdateRoleAsync(role, "Gestion", []));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.SetRoleActiveAsync(role, false));
    }

    [Fact]
    public void CompanyAdministratorDoesNotReceiveGlobalCatalogAdministration()
    {
        var permissions = SecurityPermissionCatalog.RoleMappings[SecurityRoleNames.AdministradorEmpresa];
        Assert.Contains(SecurityPermissions.EmpresaConfigurar, permissions);
        Assert.Contains(SecurityPermissions.SeguridadUsuarios, permissions);
        Assert.DoesNotContain(SecurityPermissions.CatalogosAdministrar, permissions);
        var owner = SecurityPermissionCatalog.RoleMappings[SecurityRoleNames.AdministradorSistema];
        Assert.Contains(SecurityPermissions.SeguridadUsuarios, owner);
        Assert.DoesNotContain(SecurityPermissions.CatalogosAdministrar, owner);
    }

    [Fact]
    public async Task CompanyAdministratorCannotModifySystemOwner()
    {
        var owner = Guid.NewGuid();
        var role = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, EmpresaId = Guid.NewGuid(), UserId = Guid.NewGuid() };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        db.SecurityRoles.Add(new SecurityRoleEntity { Id = role, Name = SecurityRoleNames.AdministradorSistema, IsActive = true });
        db.SecurityUserRoles.Add(new SecurityUserRoleEntity { UserId = owner, RoleId = role });
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        var repo = new EfSecurityUserRepository(db, tenant);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.UpdatePerfilAsync(owner, [SecurityRoleNames.AdministradorEmpresa], null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.UpdateEstadoAsync(owner, "Inactivo", null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ConfigureSupervisorPinAsync(owner, "hash"));
    }
}
