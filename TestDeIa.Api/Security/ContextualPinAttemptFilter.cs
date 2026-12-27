using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using TestDeIa.Shared.Requests.Auditoria;

namespace TestDeIa.Api.Security;

// Limits PIN guesses without throttling ordinary sales. Use a shared limiter at the gateway
// when deploying multiple API instances.
public sealed class ContextualPinAttemptFilter(IMemoryCache cache) : IActionFilter
{
    private static readonly object Gate = new();
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var hasPin = context.ActionArguments.Values.Any(value => value is AutorizarAccionRequest ||
            value?.GetType().GetProperty("AutorizacionSupervisor")?.GetValue(value) is AutorizarAccionRequest);
        if (!hasPin) return;
        var user = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.HttpContext.User.FindFirstValue("sub");
        if (string.IsNullOrEmpty(user)) { context.Result = new UnauthorizedResult(); return; }
        lock (Gate)
        {
            var key = "contextual-pin-attempt:" + user;
            if (!cache.TryGetValue(key, out int count)) cache.Set(key, 1, TimeSpan.FromMinutes(1));
            else if (count >= 10) context.Result = new StatusCodeResult(StatusCodes.Status429TooManyRequests);
            else cache.Set(key, count + 1, TimeSpan.FromMinutes(1));
        }
    }
    public void OnActionExecuted(ActionExecutedContext context) { }
}
