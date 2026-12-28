using TestDeIa.Infrastructure.Adapters.Out.Dashboard;

namespace TestDeIa.Api.Middleware;

public sealed class DashboardQueueMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch (DashboardQueueFullException) when (!context.Response.HasStarted)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.Headers.RetryAfter = "5";
            await context.Response.WriteAsJsonAsync(new { message = "El dashboard está ocupado. Intenta nuevamente en unos segundos." });
        }
    }
}
