using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Application.Modules.Cobranza.Ports.In;
using TestDeIa.Shared.Requests.Cobranza;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize(Policy = SecurityPolicyNames.ComprasCuentasPorPagar)]
[Route("api/cobranza")]
public sealed class CobranzaController(ICobranzaService service, IConfiguration configuration) : ControllerBase
{
    [HttpGet("configuracion")]
    public async Task<IActionResult> ObtenerConfiguracion(CancellationToken cancellationToken) =>
        Ok(await service.ObtenerConfiguracionAsync(cancellationToken));

    [HttpPut("configuracion")]
    public async Task<IActionResult> GuardarConfiguracion(GuardarCobranzaConfiguracionRequest request, CancellationToken cancellationToken)
    {
        try { await service.GuardarConfiguracionAsync(request, cancellationToken); return NoContent(); }
        catch (InvalidOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpGet("cartera")]
    public async Task<IActionResult> Cartera([FromQuery] string? termino, CancellationToken cancellationToken) =>
        Ok(await service.ObtenerCarteraAsync(termino, cancellationToken));

    [HttpGet("gestiones")]
    public async Task<IActionResult> Gestiones([FromQuery] Guid? facturaId, CancellationToken cancellationToken) =>
        Ok(await service.ObtenerGestionesAsync(facturaId, cancellationToken));

    [HttpPost("promesas")]
    public async Task<IActionResult> RegistrarPromesa(RegistrarPromesaPagoRequest request, CancellationToken cancellationToken)
    {
        try { await service.RegistrarPromesaAsync(request, GetUserId(), cancellationToken); return NoContent(); }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("clientes/{clienteId:guid}/portal")]
    public async Task<IActionResult> CrearEnlace(Guid clienteId, CancellationToken cancellationToken)
    {
        try
        {
            var baseUrl = configuration["Integraciones:WhatsApp:PublicClientPortalBaseUrl"];
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var publicBase) || publicBase.Scheme != Uri.UriSchemeHttps || publicBase.IsLoopback)
                return Conflict(new { message = "Configura una URL pública HTTPS para habilitar el portal de clientes." });
            var token = await service.CrearEnlacePortalAsync(clienteId, GetUserId(), cancellationToken);
            return Ok(new { Url = new Uri(publicBase, $"estado-cuenta/{Uri.EscapeDataString(token.Token)}").AbsoluteUri, token.ExpiraAt });
        }
        catch (InvalidOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpDelete("clientes/{clienteId:guid}/portal")]
    public async Task<IActionResult> RevocarEnlaces(Guid clienteId, CancellationToken cancellationToken)
    {
        try { await service.RevocarEnlacesPortalAsync(clienteId, cancellationToken); return NoContent(); }
        catch (InvalidOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpPost("facturas/{facturaId:guid}/recordatorio")]
    public async Task<IActionResult> Recordatorio(Guid facturaId, CancellationToken cancellationToken)
    {
        try { return Ok(new { enviado = await service.EnviarRecordatorioManualAsync(facturaId, GetUserId(), cancellationToken) }); }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    private Guid? GetUserId() => Guid.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;
}
