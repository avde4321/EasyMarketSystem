using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Modules.Inventario.Ports.In;
using TestDeIa.Infrastructure.Adapters.Out.Security;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Shared.Requests.Inventario;
using TestDeIa.Shared.Requests.Auditoria;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Inventario;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class InventarioController : ControllerBase
{
    private readonly IInventarioUseCase inventarioUseCase;
    private readonly ForensicAuditService forensicAuditService;
    private readonly TestDeIaDbContext dbContext;

    public InventarioController(IInventarioUseCase inventarioUseCase, ForensicAuditService forensicAuditService, TestDeIaDbContext dbContext)
    {
        this.inventarioUseCase = inventarioUseCase;
        this.forensicAuditService = forensicAuditService;
        this.dbContext = dbContext;
    }

    [HttpGet("bodegas")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetBodegas(CancellationToken cancellationToken = default)
    {
        return Ok(await inventarioUseCase.GetBodegasAsync(cancellationToken));
    }

    [HttpGet("stock-consulta/bodegas")]
    [Authorize(Policy = SecurityPolicyNames.InventarioStockConsultar)]
    public async Task<IActionResult> GetBodegasParaConsultaStock(CancellationToken cancellationToken = default)
    {
        var bodegas = await inventarioUseCase.GetBodegasAsync(cancellationToken);
        return Ok(bodegas.Where(bodega => bodega.IsActive).Select(bodega => new BodegaStockConsultaResponse
        {
            Id = bodega.Id,
            Codigo = bodega.Codigo,
            Nombre = bodega.Nombre,
            EsPrincipal = bodega.EsPrincipal
        }));
    }

    [HttpGet("stock-consulta/productos")]
    [Authorize(Policy = SecurityPolicyNames.InventarioStockConsultar)]
    public async Task<IActionResult> GetProductosParaConsultaStock(
        [FromQuery] string? term,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 12,
        [FromQuery] Guid? bodegaId = null,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = QueryDefaults.NormalizePaging(skip, take);
        var page = await inventarioUseCase.GetConsultaProductosPagedAsync(term, skip, take, bodegaId, cancellationToken);
        return Ok(new PagedResultResponse<ProductoStockConsultaResponse>
        {
            Items = page.Items.Select(producto => new ProductoStockConsultaResponse
            {
                Id = producto.Id,
                Codigo = producto.Codigo,
                Nombre = producto.Nombre,
                UnidadMedida = producto.UnidadMedida,
                StockActual = producto.StockActual
            }).ToArray(),
            TotalCount = page.TotalCount,
            Skip = page.Skip,
            Take = page.Take
        });
    }

    [HttpGet("bodegas/{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetBodegaById(Guid id, CancellationToken cancellationToken = default)
    {
        var bodega = await inventarioUseCase.GetBodegaByIdAsync(id, cancellationToken);
        return bodega is null ? NotFound() : Ok(bodega);
    }

    [HttpPost("bodegas")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> CreateBodega([FromBody] BodegaRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var bodega = await inventarioUseCase.CreateBodegaAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetBodegaById), new { id = bodega.Id }, bodega);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPut("bodegas/{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> UpdateBodega(Guid id, [FromBody] BodegaRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var bodega = await inventarioUseCase.UpdateBodegaAsync(id, request, cancellationToken);
            return bodega is null ? NotFound() : Ok(bodega);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpGet("productos")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetProductos([FromQuery] string? term, [FromQuery] int skip = 0, [FromQuery] int take = 10, [FromQuery] Guid? bodegaId = null, CancellationToken cancellationToken = default)
    {
        (skip, take) = QueryDefaults.NormalizePaging(skip, take);
        var productos = await inventarioUseCase.GetCatalogoPagedAsync(term, skip, take, bodegaId, cancellationToken);
        return Ok(productos);
    }

    [HttpGet("productos/consulta")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetProductosConsulta(
        [FromQuery] string? term,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 10,
        [FromQuery] Guid? bodegaId = null,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = QueryDefaults.NormalizePaging(skip, take);
        return Ok(await inventarioUseCase.GetConsultaProductosPagedAsync(term, skip, take, bodegaId, cancellationToken));
    }

    [HttpGet("productos/resumen")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetResumenProductosConsulta(
        [FromQuery] string? term,
        [FromQuery] Guid? bodegaId = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await inventarioUseCase.GetResumenConsultaAsync(term, bodegaId, cancellationToken));
    }

    [HttpGet("productos/{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetProductoById(Guid id, CancellationToken cancellationToken)
    {
        var producto = await inventarioUseCase.GetProductoByIdAsync(id, cancellationToken);
        return producto is null ? NotFound() : Ok(producto);
    }

    [HttpPost("productos")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> CreateProducto(
        [FromBody] ProductoRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var producto = await inventarioUseCase.CreateProductoAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetProductoById), new { id = producto.Id }, producto);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPut("productos/{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> UpdateProducto(
        Guid id,
        [FromBody] ProductoRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var before = await inventarioUseCase.GetProductoByIdAsync(id, cancellationToken);
            if (before is null) return NotFound();
            var changedPrice = before.PrecioVenta != request.PrecioVenta;
            var authorizer = changedPrice
                ? await forensicAuditService.AuthorizeActionAsync("CambioPrecio", request.AutorizacionSupervisor, cancellationToken)
                : Guid.Empty;
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var producto = await inventarioUseCase.UpdateProductoAsync(id, request, cancellationToken);
            if (producto is not null && changedPrice)
            {
                await forensicAuditService.RecordAsync(authorizer, "CambioPrecio", "Producto", id,
                    new { before.Codigo, before.Nombre, before.PrecioVenta },
                    new { producto.Codigo, producto.Nombre, producto.PrecioVenta },
                    HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            return producto is null ? NotFound() : Ok(producto);
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [TestDeIa.Api.Security.RequirePlanModule(TestDeIa.Domain.Modules.Saas.Enums.SaasModule.KardexAvanzado)]
    [HttpGet("productos/{id:guid}/kardex")]
    [Authorize(Policy = SecurityPolicyNames.DatosSensiblesEmpresa)]
    public async Task<IActionResult> GetKardex(Guid id, [FromQuery] Guid? bodegaId = null, [FromQuery] DateTime? desde = null, [FromQuery] DateTime? hasta = null, CancellationToken cancellationToken = default)
    {
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-5)).Date;
        var limit = TestDeIa.Api.Security.TemporalRangeFilter.Limits(HttpContext.RequestServices.GetRequiredService<IConfiguration>(), "Inventario.GetKardex").Days;
        var start = DateTime.SpecifyKind((desde ?? today.AddDays(-Math.Min(30, limit) + 1)).Date, DateTimeKind.Unspecified);
        var end = DateTime.SpecifyKind((hasta ?? today).Date, DateTimeKind.Unspecified);
        var error = TestDeIa.Shared.Validation.TemporalRangePolicy.ValidateDays(start, end,
            limit);
        if (error is not null) return BadRequest(new { message = error });
        var offset = TimeSpan.FromHours(-5);
        var movimientos = await inventarioUseCase.GetKardexAsync(id, bodegaId, cancellationToken,
            new DateTimeOffset(start, offset), new DateTimeOffset(end.AddDays(1), offset));
        return Ok(movimientos);
    }

    [HttpGet("productos/{id:guid}/disponibilidad-bodegas")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetDisponibilidadEnOtrasBodegas(
        Guid id,
        [FromQuery] Guid? bodegaActualId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await inventarioUseCase.GetDisponibilidadEnOtrasBodegasAsync(id, bodegaActualId, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpGet("alertas-stock")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetAlertasStock(CancellationToken cancellationToken = default)
    {
        return Ok(await inventarioUseCase.GetAlertasStockAsync(cancellationToken));
    }

    [HttpPost("productos/{id:guid}/ajustes")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> AjustarStock(
        Guid id,
        [FromBody] AjusteStockRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var before = await inventarioUseCase.GetProductoByIdAsync(id, cancellationToken);
            if (before is null) return NotFound();
            var authorizer = await forensicAuditService.AuthorizeActionAsync("AjusteInventario", request.AutorizacionSupervisor, cancellationToken);
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var producto = await inventarioUseCase.AjustarStockAsync(id, request, cancellationToken);
            if (producto is not null)
            {
                await forensicAuditService.RecordAsync(authorizer, "AjusteInventario", "Producto", id,
                    new { before.Codigo, before.Nombre, before.StockActual },
                    new { producto.Codigo, producto.Nombre, producto.StockActual, request.BodegaId, request.TipoMovimiento, request.Cantidad, request.Concepto },
                    HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            return producto is null ? NotFound() : Ok(producto);
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("movimientos/compra")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> RegistrarCompra([FromBody] IngresoCompraRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var producto = await inventarioUseCase.RegistrarCompraAsync(request, cancellationToken);
            return producto is null ? NotFound() : Ok(producto);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("movimientos/merma")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> RegistrarMerma([FromBody] EgresoMermaRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var producto = await inventarioUseCase.RegistrarMermaAsync(request, cancellationToken);
            return producto is null ? NotFound() : Ok(producto);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("movimientos/transferencia")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> TransferirStock([FromBody] TransferenciaInventarioRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var producto = await inventarioUseCase.TransferirStockAsync(request, cancellationToken);
            return producto is null ? NotFound() : Ok(producto);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpGet("transferencias")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetTransferencias(
        [FromQuery] string? estado,
        [FromQuery] Guid? bodegaOrigenId,
        [FromQuery] Guid? bodegaDestinoId,
        CancellationToken cancellationToken = default)
    {
        return Ok(await inventarioUseCase.GetTransferenciasAsync(estado, bodegaOrigenId, bodegaDestinoId, cancellationToken));
    }

    [HttpGet("transferencias/{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetTransferenciaById(Guid id, CancellationToken cancellationToken = default)
    {
        var transferencia = await inventarioUseCase.GetTransferenciaByIdAsync(id, cancellationToken);
        return transferencia is null ? NotFound() : Ok(transferencia);
    }

    [HttpPost("transferencias")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> CreateTransferencia([FromBody] TransferenciaInventarioFormalRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var transferencia = await inventarioUseCase.CreateTransferenciaAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetTransferenciaById), new { id = transferencia.Id }, transferencia);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("transferencias/{id:guid}/despachar")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> DespacharTransferencia(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var transferencia = await inventarioUseCase.DespacharTransferenciaAsync(id, cancellationToken);
            return transferencia is null ? NotFound() : Ok(transferencia);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("transferencias/{id:guid}/recibir")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> RecibirTransferencia(Guid id, [FromBody] RecepcionTransferenciaInventarioRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var transferencia = await inventarioUseCase.RecibirTransferenciaAsync(id, request, cancellationToken);
            return transferencia is null ? NotFound() : Ok(transferencia);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("transferencias/{id:guid}/revertir")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> RevertirTransferencia(Guid id, [FromBody] RevertirTransferenciaRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await inventarioUseCase.RevertirTransferenciaAsync(id, request, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("tomas-fisicas")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> ProcesarTomaFisica([FromBody] TomaFisicaInventarioRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await inventarioUseCase.ProcesarTomaFisicaAsync(request, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpGet("reposicion/sugerencias")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetSugerenciasReposicion([FromQuery] Guid? bodegaId, [FromQuery] Guid? proveedorId, [FromQuery] int diasAnalisis = 30, [FromQuery] bool incluirTodos = false, CancellationToken cancellationToken = default)
    {
        try { return Ok(await inventarioUseCase.GetSugerenciasReposicionAsync(bodegaId, proveedorId, diasAnalisis, incluirTodos, cancellationToken)); }
        catch (InvalidOperationException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpPut("productos/{id:guid}/reposicion")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> ActualizarParametrosReposicion(Guid id, [FromBody] ActualizarParametrosReposicionRequest request, CancellationToken cancellationToken)
    {
        try { return await inventarioUseCase.ActualizarParametrosReposicionAsync(id, request, cancellationToken) ? NoContent() : NotFound(); }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("reposicion/orden-borrador")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> CrearOrdenCompraBorrador([FromBody] CrearOrdenCompraBorradorRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await inventarioUseCase.CrearOrdenCompraBorradorAsync(request, cancellationToken)); }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("conteos")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> AbrirConteo([FromBody] AbrirConteoInventarioRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await inventarioUseCase.AbrirConteoInventarioAsync(request, cancellationToken)); }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException) { return Conflict(new { message = "Ya existe un conteo abierto para esa bodega o no se pudo registrar la sesión." }); }
    }

    [HttpGet("conteos/{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetConteo(Guid id, CancellationToken cancellationToken)
    {
        var conteo = await inventarioUseCase.GetConteoInventarioAsync(id, cancellationToken);
        return conteo is null ? NotFound() : Ok(conteo);
    }

    [HttpGet("conteos/abiertos")]
    [Authorize(Policy = SecurityPolicyNames.InventarioView)]
    public async Task<IActionResult> GetConteosAbiertos(CancellationToken cancellationToken)
        => Ok(await inventarioUseCase.GetConteosInventarioAbiertosAsync(cancellationToken));

    [HttpPut("conteos/captura")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> RegistrarConteo([FromBody] RegistrarConteoInventarioRequest request, CancellationToken cancellationToken)
    {
        try { return await inventarioUseCase.RegistrarConteoInventarioAsync(request, cancellationToken) ? NoContent() : NotFound(); }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("conteos/{id:guid}/aprobar")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> AprobarConteo(Guid id, [FromBody] AutorizarAccionRequest authorization, CancellationToken cancellationToken)
    {
        try
        {
            var before = await inventarioUseCase.GetConteoInventarioAsync(id, cancellationToken);
            if (before is null) return NotFound();
            var authorizedBy = await forensicAuditService.AuthorizeActionAsync(ContextualPinPurpose.AprobacionConteo, authorization, cancellationToken);
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var conteo = await inventarioUseCase.AprobarConteoInventarioAsync(id, authorizedBy, cancellationToken);
            if (conteo is not null)
            {
                await forensicAuditService.RecordAsync(authorizedBy, "AjusteInventario", "ConteoInventario", id,
                    new { before.Estado, Diferencias = before.Detalles.Select(item => new { item.ProductoId, item.StockTeorico, item.CantidadContada, item.Diferencia }) },
                    new { conteo.Estado, conteo.UsuarioAprobacionId, Detalles = conteo.Detalles.Select(item => new { item.ProductoId, item.StockTeorico, item.CantidadContada, item.Diferencia }) },
                    HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            return conteo is null ? NotFound() : Ok(conteo);
        }
        catch (UnauthorizedAccessException exception) { return StatusCode(StatusCodes.Status403Forbidden, new { message = exception.Message }); }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("conteos/{id:guid}/cancelar")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> CancelarConteo(Guid id, [FromBody] CancelarConteoRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await inventarioUseCase.CancelarConteoInventarioAsync(id, request, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPost("facturas/descontar-stock")]
    [Authorize(Policy = SecurityPolicyNames.InventarioManage)]
    public async Task<IActionResult> DescontarStockPorFactura(
        [FromBody] DescontarStockFacturaRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await inventarioUseCase.DescontarStockPorFacturaAsync(request, cancellationToken);
            return NoContent();
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }
}
