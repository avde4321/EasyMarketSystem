using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Api.Security;

namespace TestDeIa.Api.Controllers;

[ApiController, Authorize, Route("api/temporal-ranges")]
public sealed class TemporalRangesController(IConfiguration configuration) : ControllerBase
{
    [HttpGet("{policy}")]
    public IActionResult Get(string policy) => policy.Length > 120 || policy.Any(c => !char.IsLetterOrDigit(c) && c != '.')
        ? BadRequest() : Ok(TemporalRangeFilter.Limits(configuration, policy));
}
