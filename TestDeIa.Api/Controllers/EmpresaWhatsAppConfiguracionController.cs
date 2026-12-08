using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Integraciones.Ports.In;
using TestDeIa.Shared.Requests.Integraciones;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize(Policy = SecurityPolicyNames.EmpresaConfigurar)]
[Route("api/empresa/whatsapp")]
public sealed class EmpresaWhatsAppConfiguracionController(
    IWhatsAppConfiguracionService service,
    IWhatsAppService whatsAppService,
    ITenantContextAccessor tenant) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener(CancellationToken cancellationToken) =>
        Ok(await service.ObtenerAsync(cancellationToken));

    [HttpGet("consulta")]
    public async Task<IActionResult> ObtenerAsignadas(CancellationToken cancellationToken) =>
        Ok(await service.ObtenerAsignadasAsync(cancellationToken));

    [HttpPut]
    public async Task<IActionResult> Guardar([FromBody] WhatsAppConfiguracionRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await service.GuardarAsync(request, cancellationToken)); }
        catch (UnauthorizedAccessException exception) { return StatusCode(StatusCodes.Status403Forbidden, new { message = exception.Message }); }
        catch (InvalidOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpPost("probar")]
    public async Task<IActionResult> Probar(CancellationToken cancellationToken)
    {
        if (tenant.EmpresaId is not { } empresaId || empresaId == Guid.Empty)
            return BadRequest(new { message = "Selecciona una empresa antes de probar WhatsApp." });
        try { return Ok(await whatsAppService.ProbarConfiguracionAsync(empresaId, cancellationToken)); }
        catch (InvalidOperationException exception) { return BadRequest(new { message = exception.Message }); }
        catch (HttpRequestException exception) { return Problem(statusCode: 502, title: "No se pudo conectar con Meta", detail: exception.Message); }
    }
}
