using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Api.Middleware;
using TestDeIa.Infrastructure.Adapters.Out.Contabilidad;
using TestDeIa.Infrastructure.Adapters.Out.Empresa;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Security;

namespace TestDeIa.Tests.Tenancy;

public sealed class PlatformOwnerIsolationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlatformNeverAcquiresTenantEvenWhenOwnerOrMember(bool owned)
    {
        var actor = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var company = new EmpresaEmisoraEntity { Id = Guid.NewGuid(), OwnerUserId = owned ? actor : Guid.NewGuid() };
        db.EmpresasEmisoras.Add(company);
        var user = new SecurityUserEntity { Id = actor, EmpresaId = company.Id, IsActive = true };
        var role = new SecurityRoleEntity { Id = Guid.NewGuid(), Name = SecurityRoleNames.SuperAdministrador, IsActive = true };
        db.SecurityUserRoles.Add(new SecurityUserRoleEntity { UserId = actor, User = user, RoleId = role.Id, Role = role });
        db.SecurityUserEmpresas.Add(new SecurityUserEmpresaEntity { SecurityUserId = actor, EmpresaId = company.Id, Empresa = company });
        await db.SaveChangesAsync();
        var http = new DefaultHttpContext();
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test"));
        http.Request.Path = "/api/dashboard";
        http.Request.Method = "GET";
        http.Request.Headers["X-Empresa-Id"] = company.Id.ToString();
        http.Response.Body = new MemoryStream();
        var reached = false;
        await new TenantResolutionMiddleware(async _ =>
        {
            reached = true;
            Assert.True(tenant.IsPlatformOwner);
            Assert.Null(tenant.EmpresaId);
            Assert.Empty(await new EfEmpresaRepository(db, tenant, new CatalogoNiifSeed()).GetMineAsync());
            await new PlatformOwnerBoundaryMiddleware(_ => throw new Exception("ERP access granted" )).InvokeAsync(http, tenant, db);
        }).InvokeAsync(http, tenant, db);
        Assert.True(reached);
        Assert.Equal(StatusCodes.Status403Forbidden, http.Response.StatusCode);
        Assert.Empty(await db.EmpresasEmisoras.AsNoTracking().ToListAsync());
    }

    [Theory]
    [InlineData("/api/dashboard", false)]
    [InlineData("/api/clientes", false)]
    [InlineData("/api/v1/saas/billing/admin/dashboard", true)]
    [InlineData("/api/v1/saas/billing/admin/payments", true)]
    [InlineData("/api/v1/saas/billing/admin/consumption", true)]
    public async Task PlatformBoundaryAppliesEvenWithoutRoleInJwt(string path, bool allowed)
    {
        var actor = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, UserId = actor };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        var role = new SecurityRoleEntity { Id = Guid.NewGuid(), Name = SecurityRoleNames.SuperAdministrador, IsActive = true };
        db.SecurityUserRoles.Add(new SecurityUserRoleEntity { UserId = actor, User = new SecurityUserEntity { Id = actor, IsActive = true }, RoleId = role.Id, Role = role });
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        var http = new DefaultHttpContext();
        http.Request.Path = path;
        http.Request.Method = "GET";
        http.Response.Body = new MemoryStream();
        var reached = false;
        await new PlatformOwnerBoundaryMiddleware(_ => { reached = true; return Task.CompletedTask; }).InvokeAsync(http, tenant, db);
        Assert.Equal(allowed, reached);
        Assert.Equal(allowed ? 200 : 403, http.Response.StatusCode);
    }
}
