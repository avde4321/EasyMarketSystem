using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Infrastructure.Adapters.Out.Security;
using TestDeIa.Shared.Requests.Auditoria;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Route("api/forensic-audit")]
[Authorize]
public sealed class ForensicAuditController(ForensicAuditService service) : ControllerBase
{
    [HttpGet("configuration")]
    [Authorize(Policy = SecurityPolicyNames.DatosSensiblesEmpresa)]
    public async Task<IActionResult> GetConfiguration(CancellationToken ct) => Ok(await service.GetConfigurationAsync(ct));

    [HttpPut("configuration")]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    [Authorize(Policy = SecurityPolicyNames.DatosSensiblesEmpresa)]
    public async Task<IActionResult> SaveConfiguration(AuditoriaConfiguracionRequest request, CancellationToken ct)
    {
        try
        {
            await service.SaveConfigurationAsync(request, ct);
            return NoContent();
        }
        catch (ArgumentOutOfRangeException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpGet("supervisors")]
    public async Task<IActionResult> Supervisors(CancellationToken ct) => Ok(await service.GetSupervisorsAsync(ct));

    [HttpGet("contextual-pins/recipients")]
    [Authorize(Policy = SecurityPolicyNames.SeguridadAprobarAcciones)]
    public async Task<IActionResult> PinRecipients(CancellationToken ct) => Ok(await service.GetPinRecipientsAsync(ct));

    [HttpGet("contextual-pins/issued")]
    [Authorize(Policy = SecurityPolicyNames.SeguridadAprobarAcciones)]
    public async Task<IActionResult> IssuedPins(CancellationToken ct) => Ok(await service.GetIssuedPinsAsync(ct));

    [HttpPost("contextual-pins")]
    [Authorize(Policy = SecurityPolicyNames.SeguridadAprobarAcciones)]
    public async Task<IActionResult> CreatePin(CreateContextualPinRequest request, CancellationToken ct)
    {
        try { return Ok(await service.CreateContextualPinAsync(request, ct)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("contextual-pins")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ContextualPins([FromQuery] string purpose, CancellationToken ct)
    {
        try { return Ok(await service.GetContextualPinsAsync(purpose, ct)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpDelete("contextual-pins/{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.SeguridadAprobarAcciones)]
    public async Task<IActionResult> RevokePin(Guid id, CancellationToken ct)
    {
        try { await service.RevokeContextualPinAsync(id, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet]
    [Authorize(Policy = SecurityPolicyNames.DatosSensiblesEmpresa)]
    public async Task<IActionResult> GetAudit([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? action, [FromQuery] string? entity, [FromQuery] int skip = 0,
        [FromQuery] int take = 50, [FromQuery] Guid? documentId = null, [FromQuery] Guid? userId = null,
        [FromQuery] string? detail = null, CancellationToken ct = default)
    {
        if (from.HasValue && to.HasValue && from.Value >= to.Value)
            return BadRequest(new { message = "El intervalo de fechas no es válido." });
        if (skip < 0 || take is < 1 or > 200)
            return BadRequest(new { message = "La paginación requiere skip >= 0 y take entre 1 y 200." });
        if (documentId == Guid.Empty || userId == Guid.Empty || detail?.Length > 200)
            return BadRequest(new { message = "Los identificadores o el texto de búsqueda no son válidos." });
        var records = await service.GetAuditAsync(from, to, action, entity, skip, take, ct, documentId, userId, detail);
        return Ok(records);
    }

}
