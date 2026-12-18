using Microsoft.EntityFrameworkCore;
using TestDeIa.Domain.Modules.Inventario;
using TestDeIa.Infrastructure.Persistence;

namespace TestDeIa.Infrastructure.Adapters.Out.Facturacion;

public static class NotaCreditoStockAutorizado
{
    // Called under the per-document SRI processing lease, after authorization.
    public static async Task ApplyAsync(TestDeIaDbContext db, Guid empresaId, Guid notaId, CancellationToken ct)
    {
        var note = await db.ComprobanteCabecera.IgnoreQueryFilters().Include(x => x.Detalles)
            .SingleAsync(x => x.EmpresaId == empresaId && x.Id == notaId && x.TipoDocumentoId == "04", ct);
        if (note.Estado != TestDeIa.Domain.Modules.Facturacion.Entities.FacturaEstado.AUTORIZADO || note.ComprobanteModificadoId is not Guid invoiceId)
            throw new InvalidOperationException("La devolución requiere una nota de crédito autorizada y una factura origen.");
        var reference = $"Nota credito {note.Establecimiento}-{note.PuntoEmision}-{note.Secuencial:000000000}";
        if (await db.KardexMovimientos.IgnoreQueryFilters().AnyAsync(x => x.EmpresaId == empresaId && x.FacturaId == invoiceId &&
            x.TipoMovimiento == TipoMovimientoInventario.DevolucionVenta && x.Referencia == reference, ct)) return;
        var invoice = await db.Facturas.IgnoreQueryFilters().Include(x => x.Detalles)
            .SingleAsync(x => x.EmpresaId == empresaId && x.Id == invoiceId, ct);
        var productIds = note.Detalles.Select(x => x.ProductoId).Distinct().ToArray();
        var products = await db.Productos.IgnoreQueryFilters().Include(x => x.ProductosBodega)
            .Where(x => x.EmpresaId == empresaId && productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        foreach (var line in note.Detalles)
        {
            var source = invoice.Detalles.SingleOrDefault(x => x.Id == line.FacturaDetalleOrigenId);
            if (source is null || !products.TryGetValue(line.ProductoId, out var product) || source.ProductoId != product.Id)
                throw new InvalidOperationException("La nota contiene una línea ajena a la factura origen.");
            if (product.ControlaStock)
                NotaCreditoService.IncrementarExistenciaYRegistrarKardex(db, invoice, product, source, line.Cantidad, reference, DateTimeOffset.UtcNow);
        }
        await db.SaveChangesAsync(ct);
    }
}
