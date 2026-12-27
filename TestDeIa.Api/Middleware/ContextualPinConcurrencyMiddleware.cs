using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Api.Middleware;

public sealed class ContextualPinConcurrencyMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch (DbUpdateConcurrencyException ex) when (!context.Response.HasStarted && ex.Entries.Any(x => x.Entity is ContextualPinEntity))
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(new { message = "La autorización ya fue usada o revocada. Solicita un nuevo PIN." });
        }
    }
}
