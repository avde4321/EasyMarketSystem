using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Api.Security;
using TestDeIa.Domain.Modules.Proformas.Enums;
using TestDeIa.Domain.Modules.Proformas.Services;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Integraciones;
using TestDeIa.Shared.Responses.Integraciones;

namespace TestDeIa.Api.Controllers;

[ApiController, Route("api/v1")]
public sealed class ExternalApiV1Controller(TestDeIaDbContext db) : ControllerBase
{
    [HttpGet("catalog/products"), EnableRateLimiting("external-api"), Authorize(AuthenticationSchemes = ApiKeyAuthenticationDefaults.Scheme, Policy = "external-api-catalog-read")]
    public async Task<IActionResult> Catalog([FromQuery] Guid warehouseId, [FromQuery] string? term, [FromQuery] int skip = 0, [FromQuery] int take = 50, CancellationToken ct = default)
    {
        var empresaId = CompanyId();
        if (empresaId == Guid.Empty || warehouseId == Guid.Empty) return BadRequest(new { message = "Bodega obligatoria." });
        var warehouseExists = await db.Bodegas.AsNoTracking().AnyAsync(x => x.Id == warehouseId && x.EmpresaId == empresaId && x.IsActive, ct);
        if (!warehouseExists) return NotFound(new { message = "Bodega no encontrada para la empresa de la API key." });
        skip = Math.Clamp(skip, 0, 1_000_000); take = Math.Clamp(take, 1, 100);
        var query = db.Productos.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.IsActive);
        if (!string.IsNullOrWhiteSpace(term))
        {
            var normalized = term.Trim();
            query = query.Where(x => x.Codigo.Contains(normalized) || x.Nombre.Contains(normalized));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Codigo).ThenBy(x => x.Id).Skip(skip).Take(take)
            .Select(p => new ExternalProductResponse(p.Id, p.Codigo, p.Nombre, p.UnidadMedida, p.PrecioVenta, p.PorcentajeIva, p.ControlaStock,
                p.ProductosBodega.Where(s => s.EmpresaId == empresaId && s.BodegaId == warehouseId && s.EsActivo).Select(s => (decimal?)s.StockActual).FirstOrDefault() ?? 0m))
            .ToListAsync(ct);
        return Ok(new { items, totalCount = total, skip, take, warehouseId });
    }

    [HttpPost("orders"), EnableRateLimiting("external-api"), Authorize(AuthenticationSchemes = ApiKeyAuthenticationDefaults.Scheme, Policy = "external-api-orders-write")]
    public async Task<IActionResult> CreateOrder([FromBody] ExternalOrderRequest request, CancellationToken ct)
    {
        var empresaId = CompanyId();
        if (empresaId == Guid.Empty || request.ClienteId == Guid.Empty || request.BodegaId == Guid.Empty || request.Items.Count is < 1 or > 100)
            return BadRequest(new { message = "Empresa, cliente, bodega y entre 1 y 100 productos son obligatorios." });
        if (request.Items.Any(x => x.ProductoId == Guid.Empty || x.Cantidad <= 0) || request.Items.Select(x => x.ProductoId).Distinct().Count() != request.Items.Count)
            return BadRequest(new { message = "Las líneas deben tener productos únicos y cantidades positivas." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        // This lookup is scoped explicitly because API-key identities have no human user assignment; the key itself is the tenant boundary.
        var company = await db.EmpresasEmisoras.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == empresaId && x.IsActive, ct);
        if (company is null) return NotFound(new { message = "Empresa no disponible." });
        if (!await db.Clientes.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId && x.PersonaId == request.ClienteId && x.IsActive, ct))
            return BadRequest(new { message = "El cliente no pertenece a la empresa asociada a la API key o está inactivo." });
        if (!await db.Bodegas.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId && x.Id == request.BodegaId && x.IsActive, ct))
            return BadRequest(new { message = "La bodega no pertenece a la empresa asociada a la API key o está inactiva." });

        var ids = request.Items.Select(x => x.ProductoId).ToArray();
        var products = await db.Productos.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.IsActive && ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        if (products.Count != ids.Length) return BadRequest(new { message = "Uno o más productos no pertenecen a la empresa o están inactivos." });
        foreach (var item in request.Items)
        {
            var product = products[item.ProductoId];
            if (product.ControlaStock)
            {
                var stock = await db.ProductosBodega.AsNoTracking().Where(x => x.EmpresaId == empresaId && x.BodegaId == request.BodegaId && x.ProductoId == product.Id && x.EsActivo).Select(x => (decimal?)x.StockActual).SingleOrDefaultAsync(ct);
                if (!stock.HasValue || stock.Value < item.Cantidad) return Conflict(new { message = $"Existencia insuficiente o no configurada para el producto {product.Codigo}." });
            }
        }

        var previous = await db.Proformas.Where(x => x.EmpresaId == empresaId).OrderByDescending(x => x.Secuencial).Select(x => x.Secuencial).FirstOrDefaultAsync(ct);
        var nextNumber = int.TryParse(previous, out var parsed) ? parsed + 1 : 1;
        if (nextNumber > 999_999_999) return Conflict(new { message = "Se agotó la secuencia de proformas." });
        var lines = request.Items.Select(item =>
        {
            var product = products[item.ProductoId];
            return ProformaRules.CalculateLine(product.Id, item.Cantidad, product.PrecioVenta, 0, product.PorcentajeIva);
        }).ToArray();
        var totals = ProformaRules.CalculateTotals(lines);
        var proforma = new ProformaEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresaId, ClienteId = request.ClienteId, UsuarioId = company.OwnerUserId,
            BodegaId = request.BodegaId, Secuencial = nextNumber.ToString("D9"), FechaEmision = DateTimeOffset.UtcNow,
            Estado = EstadoProforma.Pendiente, SubtotalSinImpuestos = totals.SubtotalSinImpuestos, SubtotalIVA = totals.SubtotalIva,
            DescuentoTotal = 0, Total = totals.Total,
            Observacion = string.IsNullOrWhiteSpace(request.ReferenciaExterna) ? "Pedido recibido por API externa v1." : $"Pedido externo: {request.ReferenciaExterna.Trim()[..Math.Min(300, request.ReferenciaExterna.Trim().Length)]}",
            CreatedAt = DateTimeOffset.UtcNow
        };
        for (var i = 0; i < request.Items.Count; i++)
        {
            var amounts = lines[i];
            proforma.Detalles.Add(new ProformaDetalleEntity { Id = Guid.NewGuid(), ProformaId = proforma.Id, ProductoId = request.Items[i].ProductoId, Cantidad = amounts.Cantidad, PrecioUnitario = amounts.PrecioUnitario, Descuento = 0, TarifaIVA = amounts.TarifaIva, ValorIVA = amounts.ValorIva, Subtotal = amounts.Subtotal });
        }
        db.Proformas.Add(proforma);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        var result = new ExternalOrderResponse(proforma.Id, proforma.Secuencial, proforma.Estado.ToString(), proforma.Total, request.ReferenciaExterna);
        return Created($"/api/proformas/{proforma.Id}", result);
    }

    private Guid CompanyId() => Guid.TryParse(User.FindFirst(ApiKeyAuthenticationDefaults.CompanyClaim)?.Value, out var id) ? id : Guid.Empty;
}
