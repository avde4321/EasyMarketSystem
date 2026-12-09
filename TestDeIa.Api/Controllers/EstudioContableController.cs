using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Infrastructure.Adapters.Out.Security;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Route("api/estudio-contable")]
[Authorize(Policy = SecurityPolicyNames.ContabilidadConsolidada)]
public sealed class EstudioContableController(ForensicAuditService service) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct) => Ok(await service.GetAssignedCompaniesAsync(ct));
}
