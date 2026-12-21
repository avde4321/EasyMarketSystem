using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TestDeIa.Application.Modules.Dashboard.Ports.In;
using TestDeIa.Shared.Security;
using TestDeIa.Application.Common;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/dashboard")]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardUseCase dashboardUseCase;

    public DashboardController(IDashboardUseCase dashboardUseCase)
    {
        this.dashboardUseCase = dashboardUseCase;
    }

    [HttpGet("overview")]
    [Authorize(Roles = "AdministradorSistema,Administrador")]
    public async Task<IActionResult> GetOverview(CancellationToken cancellationToken)
    {
        return Ok(await dashboardUseCase.GetOverviewAsync(cancellationToken));
    }

    [HttpGet("operativo")]
    [Authorize(Policy = SecurityPolicyNames.DatosSensiblesEmpresa)]
    public async Task<IActionResult> GetOperativo([FromServices] ITenantContextAccessor tenant, CancellationToken cancellationToken)
    {
        if (tenant.IsPlatformOwner || tenant.EmpresaId is not Guid empresaId || empresaId == Guid.Empty) return Forbid();
        return Ok(await dashboardUseCase.GetOperativoAsync(empresaId, cancellationToken));
    }

    [HttpGet("cajero")]
    [Authorize(Roles = $"{SecurityRoleNames.Cajero},{SecurityRoleNames.AsesorComercial}")]
    public async Task<IActionResult> GetCajeroOverview(CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return Unauthorized();
        }

        return Ok(await dashboardUseCase.GetCajeroOverviewAsync(userId, cancellationToken));
    }

    [HttpGet("bodeguero")]
    [Authorize(Policy = SecurityPolicyNames.DatosSensiblesEmpresa)]
    public async Task<IActionResult> GetBodegueroOverview(CancellationToken cancellationToken)
    {
        return Ok(await dashboardUseCase.GetBodegueroOverviewAsync(cancellationToken));
    }
}
