using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Application.Modules.AnaliticaPredictiva.Ports.In;
using TestDeIa.Shared.Responses.AnaliticaPredictiva;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Route("api/analitica-predictiva")]
[Authorize(Policy = SecurityPolicyNames.DatosSensiblesEmpresa)]
public sealed class AnaliticaPredictivaController(IAnaliticaPredictivaUseCase useCase) : ControllerBase
{
    /// <summary>
    /// Analiza ventas y compras históricas de la empresa activa, calcula tendencias por producto/bodega
    /// y devuelve proyecciones explicables de demanda y reposición. No acepta EmpresaId del cliente.
    /// </summary>
    [HttpGet("analisis")]
    [ProducesResponseType(typeof(AnalisisPredictivoResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ObtenerAnalisis(
        [FromQuery] Guid? bodegaId = null,
        [FromQuery] int mesesHistoricos = 12,
        [FromQuery] int limiteProductos = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await useCase.ObtenerAnalisisAsync(bodegaId, mesesHistoricos, limiteProductos, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }
}
