using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Api.Middleware;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Security;

namespace TestDeIa.Tests.Security;

public sealed class PlatformDashboardBoundaryTests
{
    [Theory]
    [InlineData("GET", "/api/dashboard/operativo", false)]
    [InlineData("GET", "/api/dashboard/overview", false)]
    [InlineData("GET", "/api/facturas", false)]
    [InlineData("POST", "/api/inventario/ajustes", false)]
    [InlineData("GET", "/api/v1/saas/billing/admin/dashboard", true)]
    [InlineData("POST", "/api/v1/saas/billing/confirm-payment", true)]
    [InlineData("POST", "/api/v1/saas/billing/admin/dashboard", false)]
    public void OnlyPlatformRoutesAreAllowed(string method, string path, bool expected)
        => Assert.Equal(expected, PlatformOwnerBoundaryMiddleware.IsPlatformRoute(method, path));

    [Fact]
    public async Task PlatformOwnerCannotReadOperationalDashboardEvenWithCompanyContext()
    {
        var user = Guid.NewGuid();
        var role = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true, UserId = user, EmpresaId = Guid.NewGuid() };
        await using var db = new TestDeIaDbContext(new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, tenant);
        db.SecurityUsers.Add(new SecurityUserEntity { Id = user, EmpresaId = tenant.EmpresaId!.Value, IsActive = true });
        db.SecurityRoles.Add(new SecurityRoleEntity { Id = role, Name = SecurityRoleNames.SuperAdministrador, IsActive = true });
        db.SecurityUserRoles.Add(new SecurityUserRoleEntity { UserId = user, RoleId = role });
        await db.SaveChangesAsync();
        tenant.IsSystemContext = false;
        var reached = false;
        var middleware = new PlatformOwnerBoundaryMiddleware(_ => { reached = true; return Task.CompletedTask; });
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/api/dashboard/operativo";
        context.Response.Body = new MemoryStream();
        await middleware.InvokeAsync(context, tenant, db);
        Assert.False(reached);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }
}
