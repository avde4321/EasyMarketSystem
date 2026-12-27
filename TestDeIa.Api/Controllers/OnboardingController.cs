using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Onboarding;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Route("api/onboarding")]
[Authorize(Policy = SecurityPolicyNames.EmpresaConfigurar)]
public sealed class OnboardingController(OnboardingService service, ITenantContextAccessor tenant) : ControllerBase
{
    private bool HasTenant => !tenant.IsPlatformOwner && tenant.EmpresaId is Guid id && id != Guid.Empty;

    [HttpGet("estado")]
    public async Task<IActionResult> Estado(CancellationToken ct)
    {
        if (!HasTenant) return Forbid();
        var state = await service.GetAsync(ct);
        return state is null ? NotFound() : Ok(state);
    }

    [HttpPost("posponer")]
    public Task<IActionResult> Posponer(CancellationToken ct) => Visibility(true, ct);

    [HttpPost("reactivar")]
    public Task<IActionResult> Reactivar(CancellationToken ct) => Visibility(false, ct);

    [HttpPost("visto/{codigo}")]
    public async Task<IActionResult> Visto(string codigo, CancellationToken ct)
    {
        if (!HasTenant) return Forbid();
        return await service.MarkViewedAsync(codigo, ct) ? NoContent() : NotFound();
    }

    private async Task<IActionResult> Visibility(bool postpone, CancellationToken ct)
    {
        if (!HasTenant) return Forbid();
        return await service.SetVisibilityAsync(postpone, ct) ? NoContent() : NotFound();
    }
}
