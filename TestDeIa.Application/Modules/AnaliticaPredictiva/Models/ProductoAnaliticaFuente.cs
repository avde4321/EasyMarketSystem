using TestDeIa.Domain.Modules.AnaliticaPredictiva;

namespace TestDeIa.Application.Modules.AnaliticaPredictiva.Models;

public sealed record ProductoAnaliticaFuente(
    Guid ProductoId,
    string Codigo,
    string Producto,
    string NaturalezaItem,
    bool ControlaStock,
    Guid BodegaId,
    string Bodega,
    Guid? ProveedorId,
    decimal StockActual,
    decimal StockMinimo,
    decimal StockObjetivo,
    int DiasEntregaProveedor,
    decimal CostoPromedio,
    IReadOnlyCollection<ProductoPeriodoMetricas> Historico);

public sealed record ResumenPeriodoAnalitico(decimal Ventas, decimal Compras, decimal UnidadesVendidas, decimal UnidadesCompradas);

public sealed record PeriodoAnaliticoMensual(
    int Anio,
    int Mes,
    decimal Ventas,
    decimal Compras,
    decimal UnidadesVendidas,
    decimal UnidadesCompradas,
    decimal VentasProductos = 0m,
    decimal VentasServicios = 0m);
