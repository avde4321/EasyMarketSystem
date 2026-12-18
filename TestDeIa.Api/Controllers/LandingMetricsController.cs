using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace TestDeIa.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/public/landing-events")]
[EnableRateLimiting("public-client-portal")]
public sealed class LandingMetricsController(ILogger<LandingMetricsController> logger) : ControllerBase
{
    private static readonly Meter Meter = new("EasyMarket.Landing", "1.0");
    private static readonly Counter<long> Events = Meter.CreateCounter<long>("landing.events");

    [HttpPost]
    public IActionResult Record([FromBody] LandingEvent request)
    {
        if (request.Evento is not ("vista" or "registro_iniciado" or "registro_completado" or "login_clic")) return BadRequest();
        Events.Add(1, new KeyValuePair<string, object?>("evento", request.Evento));
        logger.LogInformation("LandingEvent {Evento}", request.Evento);
        return NoContent();
    }

    public sealed record LandingEvent(string Evento);
}
