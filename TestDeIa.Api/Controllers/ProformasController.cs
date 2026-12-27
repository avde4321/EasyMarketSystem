using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Application.Modules.Proformas.Ports.In;
using TestDeIa.Infrastructure.Adapters.Out.Security;
using TestDeIa.Shared.Requests.Proformas;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/proformas")]
public sealed class ProformasController(IProformaService proformaService, ForensicAuditService forensicAuditService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = SecurityPolicyNames.ProformasConsultar)]
    public async Task<IActionResult> GetPaged(
        [FromQuery] string? term,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 10,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = QueryDefaults.NormalizePaging(skip, take);
        return Ok(await proformaService.GetPagedAsync(term, skip, take, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.ProformasConsultar)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var proforma = await proformaService.GetByIdAsync(id, cancellationToken);
        return proforma is null ? NotFound() : Ok(proforma);
    }

    [HttpPost]
    [Authorize(Policy = SecurityPolicyNames.ProformasCrear)]
    public async Task<IActionResult> Create([FromBody] ProformaRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await proformaService.CreateAsync(request, cancellationToken));
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.ProformasEditar)]
    public async Task<IActionResult> Update(Guid id, [FromBody] ProformaRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var proforma = await proformaService.UpdateAsync(id, request, cancellationToken);
            return proforma is null ? NotFound() : Ok(proforma);
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("{id:guid}/anular")]
    [Authorize(Policy = SecurityPolicyNames.ProformasAnular)]
    public async Task<IActionResult> Anular(Guid id, [FromBody] AnularProformaRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var before = await proformaService.GetByIdAsync(id, cancellationToken);
            if (before is null) return NotFound();
            var authorizedBy = await forensicAuditService.AuthorizeActionAsync(ContextualPinPurpose.Anulacion, request.AutorizacionSupervisor, cancellationToken);
            if (!await proformaService.AnularAsync(id, authorizedBy, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken)) return NotFound();
            return NoContent();
        }
        catch (UnauthorizedAccessException exception) { return StatusCode(StatusCodes.Status403Forbidden, new { message = exception.Message }); }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [TestDeIa.Api.Security.RequirePlanModule(TestDeIa.Domain.Modules.Saas.Enums.SaasModule.Sri)]
    [HttpPost("{id:guid}/convertir-a-factura")]
    [Authorize(Policy = SecurityPolicyNames.ProformasConvertir)]
    public async Task<IActionResult> ConvertirAFactura(
        Guid id,
        [FromBody] ConvertirProformaAFacturaDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            request.ProformaId = id;
            return Accepted(await proformaService.ConvertirProformaAFacturaAsync(request, cancellationToken));
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }
}
