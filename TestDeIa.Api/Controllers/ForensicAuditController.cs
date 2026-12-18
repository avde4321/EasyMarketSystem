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

    [HttpPut("supervisor-pin")]
    [Authorize(Policy = SecurityPolicyNames.SeguridadAprobarAcciones)]
    [Authorize(Policy = SecurityPolicyNames.DatosSensiblesEmpresa)]
    public async Task<IActionResult> SetPin(SupervisorPinRequest request, CancellationToken ct)
    {
        try
        {
            await service.SetCurrentSupervisorPinAsync(request.Pin, ct);
            return NoContent();
        }
        catch (ArgumentException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("supervisors")]
    public async Task<IActionResult> Supervisors(CancellationToken ct) => Ok(await service.GetSupervisorsAsync(ct));

    [HttpPost("supervisor-pin/generate")]
    [Authorize(Policy = SecurityPolicyNames.SeguridadAprobarAcciones)]
    [Authorize(Policy = SecurityPolicyNames.DatosSensiblesEmpresa)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GeneratePin(CancellationToken ct)
    {
        var pin = TestDeIa.Shared.Security.SupervisorPinGenerator.Generate();
        try
        {
            await service.CreateCurrentSupervisorPinAsync(pin, ct);
            return Ok(new { pin });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("validate-pin")]
    public async Task<IActionResult> ValidatePin(AutorizarAccionRequest request, CancellationToken ct)
    {
        try
        {
            var supervisor = await service.ValidateSupervisorAsync(request, ct);
            return Ok(new { Id = supervisor.SupervisorId, supervisor.Nombre });
        }
        catch (ArgumentException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return BadRequest(new { message = "PIN inválido o supervisor sin acceso activo a esta empresa." }); }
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
