using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestDeIa.Application.Modules.Pricing.Ports.In;
using TestDeIa.Shared.Requests.Pricing;
using TestDeIa.Shared.Security;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Application.Common;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/precios")]
public sealed class PricingController(IPricingService pricing, ISaldoFavorService wallet,
    TestDeIaDbContext db, ITenantContextAccessor tenant) : ControllerBase
{
    [HttpGet("productos")]
    [Authorize(Policy = SecurityPolicyNames.CatalogosAdministrar)]
    public async Task<IActionResult> Products([FromQuery] string? term, CancellationToken ct)
    {
        if (tenant.EmpresaId is not Guid companyId || companyId == Guid.Empty) return Forbid();
        var query = db.Productos.AsNoTracking().Where(x => x.EmpresaId == companyId && x.IsActive);
        if (!string.IsNullOrWhiteSpace(term))
        {
            var value = term.Trim();
            query = query.Where(x => x.Codigo.Contains(value) || x.Nombre.Contains(value));
        }
        return Ok(await query.OrderBy(x => x.Nombre).Take(30)
            .Select(x => new { ProductoId = x.Id, x.Codigo, x.Nombre, x.PrecioVenta })
            .ToListAsync(ct));
    }
    [HttpPost("resolver")]
    [Authorize(Policy = SecurityPolicyNames.PosFacturar)]
    public async Task<IActionResult> Resolve([FromBody] PriceCartRequest request, CancellationToken ct)
    {
        try { return Ok(await pricing.ResolveAsync(request, ct)); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("listas")]
    [Authorize(Policy = SecurityPolicyNames.CatalogosAdministrar)]
    public async Task<IActionResult> Lists(CancellationToken ct) => Ok(await pricing.GetListsAsync(ct));

    [HttpPost("listas")]
    [Authorize(Policy = SecurityPolicyNames.CatalogosAdministrar)]
    public async Task<IActionResult> SaveList([FromBody] SavePriceListRequest request, CancellationToken ct)
    {
        try { await pricing.SaveListAsync(request, ct); return Ok(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpDelete("listas/{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.CatalogosAdministrar)]
    public async Task<IActionResult> DeleteList(Guid id, CancellationToken ct) { await pricing.DeleteListAsync(id, ct); return NoContent(); }

    [HttpGet("promociones")]
    [Authorize(Policy = SecurityPolicyNames.CatalogosAdministrar)]
    public async Task<IActionResult> Promotions(CancellationToken ct) => Ok(await pricing.GetPromotionsAsync(ct));

    [HttpPost("promociones")]
    [Authorize(Policy = SecurityPolicyNames.CatalogosAdministrar)]
    public async Task<IActionResult> SavePromotion([FromBody] SavePromotionRequest request, CancellationToken ct)
    {
        try { await pricing.SavePromotionAsync(request, ct); return Ok(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpDelete("promociones/{id:guid}")]
    [Authorize(Policy = SecurityPolicyNames.CatalogosAdministrar)]
    public async Task<IActionResult> DeletePromotion(Guid id, CancellationToken ct) { await pricing.DeletePromotionAsync(id, ct); return NoContent(); }

    [HttpGet("saldo-favor/{clienteId:guid}")]
    [Authorize(Policy = SecurityPolicyNames.PosFacturar)]
    public async Task<IActionResult> Wallet(Guid clienteId, CancellationToken ct) => Ok(await wallet.GetBalanceAsync(clienteId, ct));
}
