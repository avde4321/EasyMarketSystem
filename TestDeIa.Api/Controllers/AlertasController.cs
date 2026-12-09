using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Application.Modules.Alertas.Ports.In;
using TestDeIa.Shared.Responses.Alertas;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize(Policy = SecurityPolicyNames.DashboardView)]
[Route("api/alertas")]
public sealed class AlertasController(IEmpresaAlertasService service) : ControllerBase
{
    [HttpGet("resumen")]
    public async Task<ActionResult<AlertaResumenResponse>> Resumen(CancellationToken cancellationToken) =>
        Ok(await service.ObtenerResumenAsync(cancellationToken));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AlertaResponse>>> Listar([FromQuery] bool incluirRevisadas = false, CancellationToken cancellationToken = default) =>
        Ok(await service.ListarAsync(incluirRevisadas, cancellationToken));

    [HttpPost("{id:guid}/revisar")]
    public async Task<IActionResult> Revisar(Guid id, CancellationToken cancellationToken) =>
        await service.MarcarRevisadaAsync(id, cancellationToken) ? NoContent() : NotFound();

    [HttpGet("configuracion")]
    public async Task<ActionResult<AlertaConfiguracionResponse>> Configuracion(CancellationToken cancellationToken) =>
        Ok(await service.ObtenerConfiguracionAsync(cancellationToken));

    [HttpPut("configuracion")]
    public async Task<IActionResult> ActualizarConfiguracion(AlertaConfiguracionResponse config, CancellationToken cancellationToken)
    {
        try { await service.ActualizarConfiguracionAsync(config, cancellationToken); }
        catch (ArgumentOutOfRangeException exception) { return BadRequest(new { error = exception.Message }); }
        return NoContent();
    }
}
