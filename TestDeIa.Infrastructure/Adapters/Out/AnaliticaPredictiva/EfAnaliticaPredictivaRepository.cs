using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Modules.AnaliticaPredictiva.Models;
using TestDeIa.Application.Modules.AnaliticaPredictiva.Ports.Out;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Domain.Modules.AnaliticaPredictiva;
using TestDeIa.Infrastructure.Persistence;

namespace TestDeIa.Infrastructure.Adapters.Out.AnaliticaPredictiva;

public sealed class EfAnaliticaPredictivaRepository(TestDeIaDbContext dbContext) : IAnaliticaPredictivaRepository
{
    public async Task<(IReadOnlyCollection<ProductoAnaliticaFuente> Productos, ResumenPeriodoAnalitico Actual, ResumenPeriodoAnalitico Anterior, IReadOnlyCollection<PeriodoAnaliticoMensual> PeriodosMensuales)> ObtenerDatosAsync(
        Guid empresaId,
        Guid? bodegaId,
        int mesesHistoricos,
        int anioFinExclusivo,
        int mesFinExclusivo,
        CancellationToken cancellationToken = default)
    {
        if (empresaId == Guid.Empty || mesesHistoricos is < 6 or > 24 || mesFinExclusivo is < 1 or > 12)
            throw new InvalidOperationException("Los parámetros de análisis no son válidos.");

        var fin = new DateTimeOffset(anioFinExclusivo, mesFinExclusivo, 1, 0, 0, 0, TimeSpan.Zero);
        var inicio = fin.AddMonths(-mesesHistoricos);
        var periodoFin = (anioFinExclusivo * 12) + mesFinExclusivo;
        var periodoInicio = (inicio.Year * 12) + inicio.Month;

        var ventas = await (
            from detalle in dbContext.FacturaDetalles.AsNoTracking()
            join factura in dbContext.Facturas.AsNoTracking() on detalle.FacturaId equals factura.Id
            join producto in dbContext.Productos.AsNoTracking() on detalle.ProductoId equals producto.Id
            where factura.EmpresaId == empresaId &&
                  factura.BodegaId != Guid.Empty &&
                  (!bodegaId.HasValue || factura.BodegaId == bodegaId.Value) &&
                  factura.Estado == FacturaEstado.AUTORIZADO &&
                  factura.FechaEmision >= inicio && factura.FechaEmision < fin &&
                  dbContext.Bodegas.Any(bodega => bodega.Id == factura.BodegaId && bodega.EmpresaId == empresaId) &&
                  producto.EmpresaId == empresaId
            group new { detalle, producto } by new
            {
                detalle.ProductoId,
                factura.BodegaId,
                producto.Codigo,
                Nombre = producto.Nombre,
                producto.NaturalezaItem,
                producto.ControlaStock,
                Anio = factura.FechaEmision.Year,
                Mes = factura.FechaEmision.Month
            } into grupo
            select new MovimientoProductoMensual
            {
                ProductoId = grupo.Key.ProductoId,
                BodegaId = grupo.Key.BodegaId,
                Codigo = grupo.Key.Codigo,
                Producto = grupo.Key.Nombre,
                NaturalezaItem = grupo.Key.NaturalezaItem,
                ControlaStock = grupo.Key.ControlaStock,
                Anio = grupo.Key.Anio,
                Mes = grupo.Key.Mes,
                Unidades = grupo.Sum(item => item.detalle.Cantidad),
                Importe = grupo.Sum(item => item.detalle.Total),
                EsCompra = false
            })
            .ToListAsync(cancellationToken);

        var compras = await (
            from detalle in dbContext.CompraDetalles.AsNoTracking()
            join compra in dbContext.Compras.AsNoTracking() on detalle.CompraId equals compra.Id
            join producto in dbContext.Productos.AsNoTracking() on detalle.ProductoId!.Value equals producto.Id
            where detalle.EmpresaId == empresaId &&
                  compra.EmpresaId == empresaId &&
                  detalle.ProductoId.HasValue &&
                  (!bodegaId.HasValue || compra.BodegaId == bodegaId.Value) &&
                  compra.EstadoCompra == "Registrada" &&
                  compra.FechaEmision >= inicio && compra.FechaEmision < fin &&
                  dbContext.Bodegas.Any(bodega => bodega.Id == compra.BodegaId && bodega.EmpresaId == empresaId) &&
                  producto.EmpresaId == empresaId && producto.ControlaStock
            group new { detalle, producto } by new
            {
                ProductoId = detalle.ProductoId!.Value,
                compra.BodegaId,
                producto.Codigo,
                Nombre = producto.Nombre,
                producto.NaturalezaItem,
                producto.ControlaStock,
                Anio = compra.FechaEmision.Year,
                Mes = compra.FechaEmision.Month
            } into grupo
            select new MovimientoProductoMensual
            {
                ProductoId = grupo.Key.ProductoId,
                BodegaId = grupo.Key.BodegaId,
                Codigo = grupo.Key.Codigo,
                Producto = grupo.Key.Nombre,
                NaturalezaItem = grupo.Key.NaturalezaItem,
                ControlaStock = grupo.Key.ControlaStock,
                Anio = grupo.Key.Anio,
                Mes = grupo.Key.Mes,
                Unidades = grupo.Sum(item => item.detalle.Cantidad),
                Importe = grupo.Sum(item => item.detalle.CostoTotalSinImpuesto),
                EsCompra = true
            })
            .ToListAsync(cancellationToken);

        var inventario = await dbContext.ProductosBodega
            .AsNoTracking()
            .Where(item => item.EmpresaId == empresaId &&
                           item.EsActivo &&
                           (!bodegaId.HasValue || item.BodegaId == bodegaId.Value) &&
                           item.Producto.EmpresaId == empresaId && item.Producto.ControlaStock && item.Producto.IsActive &&
                           item.Bodega.EmpresaId == empresaId && item.Bodega.IsActive)
            .Select(item => new ProductoInventarioBase
            {
                ProductoId = item.ProductoId,
                Codigo = item.Producto.Codigo,
                Producto = item.Producto.Nombre,
                NaturalezaItem = item.Producto.NaturalezaItem,
                BodegaId = item.BodegaId,
                Bodega = item.Bodega.Nombre,
                ProveedorId = item.ProveedorId,
                StockActual = item.StockActual,
                StockMinimo = item.StockMinimo,
                StockObjetivo = item.StockObjetivo,
                DiasEntregaProveedor = item.DiasEntregaProveedor,
                CostoPromedio = item.Producto.CostoPromedio
            })
            .ToListAsync(cancellationToken);

        var historial = ventas.Concat(compras)
            .GroupBy(item => new { item.ProductoId, item.BodegaId, item.Anio, item.Mes })
            .Select(grupo => new ProductoPeriodoAgregado
            {
                ProductoId = grupo.Key.ProductoId,
                BodegaId = grupo.Key.BodegaId,
                Codigo = grupo.First().Codigo,
                Producto = grupo.First().Producto,
                NaturalezaItem = grupo.First().NaturalezaItem,
                ControlaStock = grupo.First().ControlaStock,
                Anio = grupo.Key.Anio,
                Mes = grupo.Key.Mes,
                UnidadesVendidas = grupo.Where(item => !item.EsCompra).Sum(item => item.Unidades),
                ImporteVentas = grupo.Where(item => !item.EsCompra).Sum(item => item.Importe),
                UnidadesCompradas = grupo.Where(item => item.EsCompra).Sum(item => item.Unidades),
                ImporteCompras = grupo.Where(item => item.EsCompra).Sum(item => item.Importe)
            })
            .ToArray();

        var porProducto = historial
            .GroupBy(item => (item.ProductoId, item.BodegaId))
            .ToDictionary(
                grupo => grupo.Key,
                grupo => (IReadOnlyCollection<ProductoPeriodoMetricas>)grupo
                    .Select(item => new ProductoPeriodoMetricas(item.Anio, item.Mes, item.UnidadesVendidas, item.ImporteVentas, item.UnidadesCompradas, item.ImporteCompras))
                    .ToArray());

        var productosInventariables = inventario.Select(item => new ProductoAnaliticaFuente(
            item.ProductoId,
            item.Codigo,
            item.Producto,
            item.NaturalezaItem,
            true,
            item.BodegaId,
            item.Bodega,
            item.ProveedorId,
            item.StockActual,
            item.StockMinimo,
            item.StockObjetivo,
            item.DiasEntregaProveedor,
            item.CostoPromedio,
            porProducto.GetValueOrDefault((item.ProductoId, item.BodegaId), Array.Empty<ProductoPeriodoMetricas>()))).ToArray();

        var clavesInventario = inventario.Select(item => (item.ProductoId, item.BodegaId)).ToHashSet();
        var articulosSinConfiguracionInventario = historial
            .Where(item => !clavesInventario.Contains((item.ProductoId, item.BodegaId)))
            .GroupBy(item => item.ProductoId)
            .Select(grupo =>
            {
                var primero = grupo.First();
                var historicoServicio = grupo
                    .GroupBy(item => (item.Anio, item.Mes))
                    .Select(mes => new ProductoPeriodoMetricas(
                        mes.Key.Anio,
                        mes.Key.Mes,
                        mes.Sum(item => item.UnidadesVendidas),
                        mes.Sum(item => item.ImporteVentas),
                        mes.Sum(item => item.UnidadesCompradas),
                        mes.Sum(item => item.ImporteCompras)))
                    .ToArray();
                return new ProductoAnaliticaFuente(
                    primero.ProductoId,
                    primero.Codigo,
                    primero.Producto,
                    primero.NaturalezaItem,
                    primero.ControlaStock,
                    Guid.Empty,
                    "Todas las bodegas",
                    null,
                    0m,
                    0m,
                    0m,
                    0,
                    0m,
                    historicoServicio);
            })
            .ToArray();
        var productos = productosInventariables.Concat(articulosSinConfiguracionInventario).ToArray();

        var actualInicio = periodoFin - 3;
        var anteriorInicio = periodoFin - 6;
        var actual = Resumir(historial, actualInicio, periodoFin);
        var anterior = Resumir(historial, anteriorInicio, actualInicio);
        var porMes = historial
            .GroupBy(item => (item.Anio, item.Mes))
            .ToDictionary(
                grupo => (grupo.Key.Anio * 12) + grupo.Key.Mes,
                grupo => new PeriodoAnaliticoMensual(
                    grupo.Key.Anio,
                    grupo.Key.Mes,
                    grupo.Sum(item => item.ImporteVentas),
                    grupo.Sum(item => item.ImporteCompras),
                    grupo.Sum(item => item.UnidadesVendidas),
                    grupo.Sum(item => item.UnidadesCompradas),
                    grupo.Where(item => !EsServicio(item.NaturalezaItem)).Sum(item => item.ImporteVentas),
                    grupo.Where(item => EsServicio(item.NaturalezaItem)).Sum(item => item.ImporteVentas)));
        var periodosMensuales = Enumerable.Range(periodoInicio, mesesHistoricos)
            .Select(periodo =>
            {
                if (porMes.TryGetValue(periodo, out var resumen)) return resumen;
                var anio = (periodo - 1) / 12;
                var mes = ((periodo - 1) % 12) + 1;
                return new PeriodoAnaliticoMensual(anio, mes, 0m, 0m, 0m, 0m, 0m, 0m);
            })
            .ToArray();
        return (productos, actual, anterior, periodosMensuales);
    }

    private static ResumenPeriodoAnalitico Resumir(IEnumerable<ProductoPeriodoAgregado> historial, int inicio, int fin)
    {
        var periodo = historial.Where(item => (item.Anio * 12) + item.Mes >= inicio && (item.Anio * 12) + item.Mes < fin).ToArray();
        return new ResumenPeriodoAnalitico(
            periodo.Sum(item => item.ImporteVentas),
            periodo.Sum(item => item.ImporteCompras),
            periodo.Sum(item => item.UnidadesVendidas),
            periodo.Sum(item => item.UnidadesCompradas));
    }

    private static bool EsServicio(string? naturalezaItem) =>
        string.Equals(naturalezaItem, "Servicio", StringComparison.OrdinalIgnoreCase);

    private sealed class MovimientoProductoMensual
    {
        public Guid ProductoId { get; init; }
        public Guid BodegaId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Producto { get; init; } = string.Empty;
        public string NaturalezaItem { get; init; } = string.Empty;
        public bool ControlaStock { get; init; }
        public int Anio { get; init; }
        public int Mes { get; init; }
        public decimal Unidades { get; init; }
        public decimal Importe { get; init; }
        public bool EsCompra { get; init; }
    }

    private sealed class ProductoInventarioBase
    {
        public Guid ProductoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Producto { get; init; } = string.Empty;
        public string NaturalezaItem { get; init; } = string.Empty;
        public Guid BodegaId { get; init; }
        public string Bodega { get; init; } = string.Empty;
        public Guid? ProveedorId { get; init; }
        public decimal StockActual { get; init; }
        public decimal StockMinimo { get; init; }
        public decimal StockObjetivo { get; init; }
        public int DiasEntregaProveedor { get; init; }
        public decimal CostoPromedio { get; init; }
    }

    private sealed class ProductoPeriodoAgregado
    {
        public Guid ProductoId { get; init; }
        public Guid BodegaId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Producto { get; init; } = string.Empty;
        public string NaturalezaItem { get; init; } = string.Empty;
        public bool ControlaStock { get; init; }
        public int Anio { get; init; }
        public int Mes { get; init; }
        public decimal UnidadesVendidas { get; init; }
        public decimal ImporteVentas { get; init; }
        public decimal UnidadesCompradas { get; init; }
        public decimal ImporteCompras { get; init; }
    }
}
