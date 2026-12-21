using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Common;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Middleware;

// Defensa del backend, incluso para JWT antiguos con permisos operativos amplios.
public sealed class PlatformOwnerBoundaryMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ITenantContextAccessor tenant, TestDeIaDbContext db)
    {
        if (tenant.UserId.HasValue && await db.SecurityUserRoles.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(x => x.UserId == tenant.UserId.Value && x.Role.Name == SecurityRoleNames.SuperAdministrador
                && x.Role.IsActive && x.User.IsActive, context.RequestAborted))
        {
            var path = context.Request.Path.Value?.TrimEnd('/') ?? "";
            var platformRoute = IsPlatformRoute(context.Request.Method, path);
            if (!platformRoute && path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails
                {
                    Status = 403, Title = "Acceso operativo no permitido",
                    Detail = "La cuenta SaaS no puede consultar datos operativos de ninguna empresa. Usa una cuenta de empresa independiente."
                }, context.RequestAborted);
                return;
            }
        }
        await next(context);
    }

    public static bool IsPlatformRoute(string method, string path)
    {
        if (HttpMethods.IsPost(method))
            return path.Equals("/api/v1/saas/billing/confirm-payment", StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/security/logout", StringComparison.OrdinalIgnoreCase);
        if (!HttpMethods.IsGet(method)) return false;
        return new[] { "/api/v1/saas/billing/admin/payments", "/api/v1/saas/billing/admin/consumption",
            "/api/v1/saas/billing/admin/dashboard", "/api/saas/plans", "/api/v1/saas/plans" }
            .Contains(path, StringComparer.OrdinalIgnoreCase)
            || path.StartsWith("/api/geografia/", StringComparison.OrdinalIgnoreCase)
            || System.Text.RegularExpressions.Regex.IsMatch(path, @"^/api/catalogos/[a-zA-Z0-9_-]+/items$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
}
