using Microsoft.EntityFrameworkCore;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Shared.Responses.Proformas;

namespace TestDeIa.Api.Reporting;

public sealed class ProformaRidePdfService(TestDeIaDbContext db, SimpleRidePdfRenderer renderer)
{
    public async Task<ProformaRidePdf?> RenderAsync(Guid empresaId, Guid proformaId, CancellationToken cancellationToken)
    {
        var proforma = await db.Proformas.IgnoreQueryFilters().AsNoTracking()
            .Include(item => item.Detalles)
            .SingleOrDefaultAsync(item => item.Id == proformaId && item.EmpresaId == empresaId, cancellationToken);
        if (proforma is null) return null;

        var customerName = await db.Clientes.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && item.PersonaId == proforma.ClienteId)
            .Select(item => item.Persona.RazonSocialONombresCompletos)
            .SingleOrDefaultAsync(cancellationToken) ?? "Cliente";
        var customerId = await db.Personas.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && item.Id == proforma.ClienteId)
            .Select(item => item.Identificacion)
            .SingleOrDefaultAsync(cancellationToken) ?? "No disponible";
        var warehouseName = await db.Bodegas.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && item.Id == proforma.BodegaId)
            .Select(item => item.Nombre)
            .SingleOrDefaultAsync(cancellationToken) ?? "Bodega no disponible";
        var emitter = await db.EmpresasEmisoras.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.Id == empresaId)
            .Select(item => new { item.RazonSocial, item.Ruc, item.DireccionMatriz })
            .SingleOrDefaultAsync(cancellationToken);
        var productIds = proforma.Detalles.Select(item => item.ProductoId).Distinct().ToArray();
        var products = await db.Productos.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && productIds.Contains(item.Id))
            .Select(item => new { item.Id, item.Codigo, item.Nombre })
            .ToDictionaryAsync(item => item.Id, cancellationToken);

        var lines = new List<string>
        {
            emitter?.RazonSocial ?? "EASYMARKET SYSTEMS",
            $"RUC emisor: {emitter?.Ruc ?? "No disponible"}",
            $"Direccion: {emitter?.DireccionMatriz ?? "No disponible"}",
            $"Proforma / Cotizacion: {proforma.Secuencial}",
            $"Fecha de emision: {proforma.FechaEmision:dd/MM/yyyy}",
            $"Valida hasta: {proforma.FechaVencimiento:dd/MM/yyyy}",
            $"Estado: {proforma.Estado}",
            $"Cliente: {customerName}",
            $"Identificacion: {customerId}",
            $"Bodega: {warehouseName}",
            string.IsNullOrWhiteSpace(proforma.Observacion) ? "Condiciones: -" : $"Condiciones: {proforma.Observacion}",
            "DETALLE"
        };

        foreach (var detail in proforma.Detalles)
        {
            var product = products.GetValueOrDefault(detail.ProductoId);
            var name = product?.Nombre ?? "Producto no disponible";
            var code = product?.Codigo ?? string.Empty;
            lines.Add($"{code} {name} | Cantidad: {detail.Cantidad:N2} | P.Unitario: {detail.PrecioUnitario:N2} | Descuento: {detail.Descuento:N2} | IVA {detail.TarifaIVA:N2}%: {detail.ValorIVA:N2} | Subtotal: {detail.Subtotal:N2}");
        }

        lines.Add($"Subtotal sin impuestos: {proforma.SubtotalSinImpuestos:N2}");
        lines.Add($"Descuento total: {proforma.DescuentoTotal:N2}");
        lines.Add($"IVA: {proforma.SubtotalIVA:N2}");
        lines.Add($"TOTAL: {proforma.Total:N2}");
        var fileName = $"PROFORMA-{proforma.Secuencial}.pdf";
        return new ProformaRidePdf(renderer.Render($"PROFORMA {proforma.Secuencial}", lines), fileName);
    }
}

public sealed record ProformaRidePdf(byte[] Content, string FileName);
