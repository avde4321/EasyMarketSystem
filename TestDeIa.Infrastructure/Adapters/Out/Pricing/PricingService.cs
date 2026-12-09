using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Pricing.Ports.In;
using TestDeIa.Domain.Modules.Precios;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Pricing;
using TestDeIa.Shared.Responses.Pricing;

namespace TestDeIa.Infrastructure.Adapters.Out.Pricing;

public sealed class PricingService(TestDeIaDbContext db, ITenantContextAccessor tenant) : IPricingService
{
    public async Task<PriceCartResponse> ResolveAsync(PriceCartRequest request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        if (request.ClienteId == Guid.Empty || request.Items.Count == 0)
            throw new InvalidOperationException("Selecciona un cliente e incluye productos para calcular precios.");
        var cliente = await db.Clientes.AsNoTracking().Where(x => x.EmpresaId == companyId && x.PersonaId == request.ClienteId && x.IsActive)
            .Select(x => new { x.TipoCliente }).SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("El cliente no está activo en la empresa seleccionada.");
        var grouped = request.Items.GroupBy(x => x.ProductoId).Select(x => new { ProductoId = x.Key, Cantidad = x.Sum(y => y.Cantidad) }).ToArray();
        if (grouped.Any(x => x.ProductoId == Guid.Empty || x.Cantidad <= 0)) throw new InvalidOperationException("Hay productos o cantidades inválidos.");
        var ids = grouped.Select(x => x.ProductoId).ToArray();
        var products = await db.Productos.AsNoTracking().Where(x => x.EmpresaId == companyId && ids.Contains(x.Id) && x.IsActive)
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        if (products.Count != ids.Length) throw new InvalidOperationException("Uno o más productos no pertenecen a la empresa activa o están inactivos.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lists = await db.ListasPrecio.AsNoTracking().Where(x => x.EmpresaId == companyId && x.IsActive && x.VigenteDesde <= today &&
            (!x.VigenteHasta.HasValue || x.VigenteHasta.Value >= today) &&
            (x.SegmentoCliente == null || x.SegmentoCliente == cliente.TipoCliente))
            .OrderByDescending(x => x.SegmentoCliente == cliente.TipoCliente).ThenByDescending(x => x.Prioridad).ThenByDescending(x => x.VigenteDesde)
            .ToArrayAsync(cancellationToken);
        var selectedList = lists.FirstOrDefault();
        var rules = selectedList is null ? [] : await db.ListaPrecioReglas.AsNoTracking()
            .Where(x => x.EmpresaId == companyId && x.ListaPrecioId == selectedList.Id && ids.Contains(x.ProductoId))
            .ToArrayAsync(cancellationToken);
        var prices = grouped.ToDictionary(x => x.ProductoId, x => PriceRules.ResolveTierPrice(products[x.ProductoId].PrecioVenta,
            rules.Where(r => r.ProductoId == x.ProductoId).Select(r => (r.CantidadMinima, r.PrecioUnitario)), x.Cantidad));
        var promoDiscounts = grouped.ToDictionary(x => x.ProductoId, _ => 0m);
        var appliedPromos = grouped.ToDictionary(x => x.ProductoId, _ => new List<string>());
        var remaining = grouped.ToDictionary(x => x.ProductoId, x => x.Cantidad);
        var now = DateTimeOffset.UtcNow;
        var promotions = await db.PromocionesPrecio.AsNoTracking().Include(x => x.Detalles)
            .Where(x => x.EmpresaId == companyId && x.IsActive && x.VigenteDesde <= now && x.VigenteHasta >= now &&
                (x.SegmentoCliente == null || x.SegmentoCliente == cliente.TipoCliente))
            .OrderBy(x => x.VigenteHasta).ToArrayAsync(cancellationToken);
        foreach (var promotion in promotions)
        {
            if (promotion.Detalles.Count == 0 || promotion.Detalles.Any(line => !remaining.ContainsKey(line.ProductoId))) continue;
            var repeats = promotion.Detalles.Min(line => (int)Math.Floor(remaining[line.ProductoId] / line.CantidadRequerida));
            if (repeats <= 0) continue;
            var eligibleByProduct = promotion.Detalles.ToDictionary(line => line.ProductoId,
                line => Math.Min(remaining[line.ProductoId], line.CantidadRequerida * repeats) * prices[line.ProductoId]);
            var subtotal = eligibleByProduct.Values.Sum();
            var discount = PriceRules.CalculatePromotionDiscount(subtotal, promotion.ValorBeneficio,
                promotion.TipoBeneficio == "Porcentaje", repeats);
            if (discount <= 0) continue;
            var allocated = 0m;
            var promotionLines = promotion.Detalles.ToArray();
            for (var lineIndex = 0; lineIndex < promotionLines.Length; lineIndex++)
            {
                var line = promotionLines[lineIndex];
                var share = lineIndex == promotionLines.Length - 1
                    ? discount - allocated
                    : Math.Round(discount * eligibleByProduct[line.ProductoId] / subtotal, 2, MidpointRounding.AwayFromZero);
                share = Math.Min(share, Math.Max(0m, eligibleByProduct[line.ProductoId] - promoDiscounts[line.ProductoId]));
                promoDiscounts[line.ProductoId] += share;
                allocated += share;
                remaining[line.ProductoId] -= line.CantidadRequerida * repeats;
                appliedPromos[line.ProductoId].Add(promotion.Nombre);
            }
        }

        var response = grouped.Select(line => new PriceCartLineResponse(line.ProductoId, line.Cantidad,
            products[line.ProductoId].PrecioVenta, prices[line.ProductoId], promoDiscounts[line.ProductoId], selectedList?.Nombre,
            appliedPromos[line.ProductoId].Distinct().ToArray())).ToArray();
        return new(response, response.Sum(x => x.DescuentoPromocion));
    }

    public async Task<IReadOnlyList<PriceListResponse>> GetListsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var lists = await db.ListasPrecio.AsNoTracking().Include(x => x.Reglas).Where(x => x.EmpresaId == companyId)
            .OrderBy(x => x.Nombre).Take(500).ToArrayAsync(cancellationToken);
        var productIds = lists.SelectMany(x => x.Reglas).Select(x => x.ProductoId).Distinct().ToArray();
        var products = await db.Productos.AsNoTracking().Where(x => x.EmpresaId == companyId && productIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        return lists.Select(x => new PriceListResponse(x.Id, x.Nombre, x.SegmentoCliente, x.Prioridad, x.VigenteDesde, x.VigenteHasta, x.IsActive,
            x.Reglas.Select(rule => new PriceRuleResponse(rule.ProductoId,
                products.GetValueOrDefault(rule.ProductoId)?.Nombre ?? "Producto inactivo",
                products.GetValueOrDefault(rule.ProductoId)?.Codigo ?? string.Empty, rule.CantidadMinima, rule.PrecioUnitario)).ToArray())).ToArray();
    }

    public async Task SaveListAsync(SavePriceListRequest request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await ValidateRulesAsync(request.Reglas.Select(x => (x.ProductoId, x.CantidadMinima, x.PrecioUnitario)).ToArray(), cancellationToken);
        if (request.VigenteHasta < request.VigenteDesde) throw new InvalidOperationException("La vigencia de la lista de precios no es válida.");
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var entity = request.Id.HasValue
            ? await db.ListasPrecio.Include(x => x.Reglas).SingleOrDefaultAsync(x => x.EmpresaId == companyId && x.Id == request.Id.Value, cancellationToken)
                ?? throw new InvalidOperationException("No existe la lista de precios en la empresa activa.")
            : new ListaPrecioEntity { Id = Guid.NewGuid(), EmpresaId = companyId };
        await ValidateProductsAsync(companyId, request.Reglas.Select(x => x.ProductoId), cancellationToken);
        entity.Nombre = request.Nombre.Trim(); entity.SegmentoCliente = Normalize(request.SegmentoCliente);
        entity.Prioridad = request.Prioridad; entity.VigenteDesde = request.VigenteDesde; entity.VigenteHasta = request.VigenteHasta; entity.IsActive = request.IsActive;
        db.ListaPrecioReglas.RemoveRange(entity.Reglas);
        entity.Reglas = request.Reglas.Select(x => new ListaPrecioReglaEntity
        { EmpresaId = companyId, ListaPrecioId = entity.Id, ProductoId = x.ProductoId, CantidadMinima = x.CantidadMinima, PrecioUnitario = x.PrecioUnitario }).ToList();
        if (!request.Id.HasValue) db.ListasPrecio.Add(entity);
        await db.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteListAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var entity = await db.ListasPrecio.SingleOrDefaultAsync(x => x.EmpresaId == companyId && x.Id == id, cancellationToken);
        if (entity is not null) { db.ListasPrecio.Remove(entity); await db.SaveChangesAsync(cancellationToken); }
    }

    public async Task<IReadOnlyList<PromotionResponse>> GetPromotionsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var promotions = await db.PromocionesPrecio.AsNoTracking().Include(x => x.Detalles).Where(x => x.EmpresaId == companyId)
            .OrderBy(x => x.VigenteDesde).Take(500).ToArrayAsync(cancellationToken);
        var ids = promotions.SelectMany(x => x.Detalles).Select(x => x.ProductoId).Distinct().ToArray();
        var products = await db.Productos.AsNoTracking().Where(x => x.EmpresaId == companyId && ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        return promotions.Select(x => new PromotionResponse(x.Id, x.Nombre, x.SegmentoCliente, x.VigenteDesde, x.VigenteHasta, x.TipoBeneficio, x.ValorBeneficio,
            x.IsActive, x.Detalles.Select(d => new PromotionLineResponse(d.ProductoId, products.GetValueOrDefault(d.ProductoId)?.Nombre ?? "Producto inactivo",
                products.GetValueOrDefault(d.ProductoId)?.Codigo ?? string.Empty, d.CantidadRequerida)).ToArray())).ToArray();
    }

    public async Task SavePromotionAsync(SavePromotionRequest request, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        if (request.VigenteHasta <= request.VigenteDesde || request.TipoBeneficio == "Porcentaje" && request.ValorBeneficio > 100 || request.Productos.Count == 0 ||
            request.Productos.Any(x => x.ProductoId == Guid.Empty || x.CantidadRequerida <= 0) || request.Productos.Select(x => x.ProductoId).Distinct().Count() != request.Productos.Count)
            throw new InvalidOperationException("Revisa fechas, beneficio y componentes del combo o promoción.");
        await ValidateProductsAsync(companyId, request.Productos.Select(x => x.ProductoId), cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var entity = request.Id.HasValue
            ? await db.PromocionesPrecio.Include(x => x.Detalles).SingleOrDefaultAsync(x => x.EmpresaId == companyId && x.Id == request.Id.Value, cancellationToken)
                ?? throw new InvalidOperationException("No existe la promoción en la empresa activa.")
            : new PromocionPrecioEntity { Id = Guid.NewGuid(), EmpresaId = companyId };
        entity.Nombre = request.Nombre.Trim(); entity.SegmentoCliente = Normalize(request.SegmentoCliente); entity.VigenteDesde = request.VigenteDesde;
        entity.VigenteHasta = request.VigenteHasta; entity.TipoBeneficio = request.TipoBeneficio; entity.ValorBeneficio = request.ValorBeneficio; entity.IsActive = request.IsActive;
        db.PromocionPrecioDetalles.RemoveRange(entity.Detalles);
        entity.Detalles = request.Productos.Select(x => new PromocionPrecioDetalleEntity
        { EmpresaId = companyId, PromocionId = entity.Id, ProductoId = x.ProductoId, CantidadRequerida = x.CantidadRequerida }).ToList();
        if (!request.Id.HasValue) db.PromocionesPrecio.Add(entity);
        await db.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeletePromotionAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var entity = await db.PromocionesPrecio.SingleOrDefaultAsync(x => x.EmpresaId == companyId && x.Id == id, cancellationToken);
        if (entity is not null) { db.PromocionesPrecio.Remove(entity); await db.SaveChangesAsync(cancellationToken); }
    }

    private async Task ValidateProductsAsync(Guid companyId, IEnumerable<Guid> source, CancellationToken ct)
    {
        var ids = source.Distinct().ToArray();
        var count = await db.Productos.CountAsync(x => x.EmpresaId == companyId && x.IsActive && ids.Contains(x.Id), ct);
        if (ids.Length == 0 || count != ids.Length) throw new InvalidOperationException("Uno o más productos del precio o promoción no están activos en esta empresa.");
    }

    private async Task ValidateRulesAsync((Guid ProductId, decimal Quantity, decimal Price)[] rules, CancellationToken ct = default)
    {
        if (rules.Length == 0 || rules.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0 || x.Price < 0) ||
            rules.Select(x => (x.ProductId, x.Quantity)).Distinct().Count() != rules.Length)
            throw new InvalidOperationException("La lista requiere reglas de cantidad y precio válidas sin duplicados.");
        await ValidateProductsAsync(RequireCompany(), rules.Select(x => x.ProductId), ct);
    }

    private Guid RequireCompany() => tenant.EmpresaId is { } id && id != Guid.Empty ? id : throw new UnauthorizedAccessException("Selecciona una empresa activa.");
    private static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
