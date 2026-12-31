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

    [HttpGet("resumen")]
    [Authorize(Roles = "AdministradorSistema,Administrador")]
    public async Task<IActionResult> GetResumen([FromServices] ITenantContextAccessor tenant, CancellationToken ct) =>
        !tenant.IsPlatformOwner && tenant.EmpresaId is Guid id && id != Guid.Empty
            ? Ok(await dashboardUseCase.GetResumenAsync(ct)) : Forbid();

    [HttpGet("insights")]
    [Authorize(Roles = "AdministradorSistema,Administrador")]
    public async Task<IActionResult> GetInsights([FromServices] ITenantContextAccessor tenant, CancellationToken ct) =>
        !tenant.IsPlatformOwner && tenant.EmpresaId is Guid id && id != Guid.Empty
            ? Ok(await dashboardUseCase.GetInsightsAsync(ct)) : Forbid();

    [HttpGet("comercial")]
    [Authorize(Roles = "AdministradorSistema,Administrador")]
    public async Task<IActionResult> GetComercial([FromServices] ITenantContextAccessor tenant, CancellationToken ct) =>
        !tenant.IsPlatformOwner && tenant.EmpresaId is Guid id && id != Guid.Empty
            ? Ok(await dashboardUseCase.GetComercialAsync(ct)) : Forbid();

    [HttpGet("prediccion")]
    [Authorize(Roles = "AdministradorSistema,Administrador")]
    public async Task<IActionResult> GetPrediccion([FromServices] ITenantContextAccessor tenant, CancellationToken ct) =>
        !tenant.IsPlatformOwner && tenant.EmpresaId is Guid id && id != Guid.Empty
            ? Ok(await dashboardUseCase.GetPrediccionAsync(ct)) : Forbid();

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
