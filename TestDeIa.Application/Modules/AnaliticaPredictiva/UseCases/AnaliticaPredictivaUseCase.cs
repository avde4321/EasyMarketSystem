using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.AnaliticaPredictiva.Ports.In;
using TestDeIa.Application.Modules.AnaliticaPredictiva.Ports.Out;
using TestDeIa.Domain.Modules.AnaliticaPredictiva;
using TestDeIa.Shared.Responses.AnaliticaPredictiva;

namespace TestDeIa.Application.Modules.AnaliticaPredictiva.UseCases;

public sealed class AnaliticaPredictivaUseCase(
    IAnaliticaPredictivaRepository repository,
    ITenantContextAccessor tenantContextAccessor) : IAnaliticaPredictivaUseCase
{
    public async Task<AnalisisPredictivoResponse> ObtenerAnalisisAsync(
        Guid? bodegaId,
        int mesesHistoricos,
        int limiteProductos,
        CancellationToken cancellationToken = default)
    {
        if (bodegaId == Guid.Empty)
            throw new InvalidOperationException("La bodega seleccionada no es válida.");

        var empresaId = tenantContextAccessor.EmpresaId;
        if (!empresaId.HasValue || empresaId.Value == Guid.Empty)
            throw new InvalidOperationException("No existe una empresa activa válida para calcular el análisis.");

        mesesHistoricos = Math.Clamp(mesesHistoricos, 6, 24);
        limiteProductos = Math.Clamp(limiteProductos, 1, 100);
        var ahoraEcuador = HoraEcuador(DateTimeOffset.UtcNow);
        var finExclusivo = new DateTime(ahoraEcuador.Year, ahoraEcuador.Month, 1);
        var inicio = finExclusivo.AddMonths(-mesesHistoricos);

        var datos = await repository.ObtenerDatosAsync(
            empresaId.Value,
            bodegaId,
            mesesHistoricos,
            finExclusivo.Year,
            finExclusivo.Month,
            cancellationToken);

        var predicciones = datos.Productos.Select(producto =>
        {
            var resultado = MotorPronosticoProducto.Calcular(
                producto.Historico,
                finExclusivo.Year,
                finExclusivo.Month,
                producto.StockActual,
                producto.StockMinimo,
                producto.StockObjetivo,
                producto.DiasEntregaProveedor);

            return new ProductoPrediccionResponse
            {
                ProductoId = producto.ProductoId,
                Codigo = producto.Codigo,
                Producto = producto.Producto,
                NaturalezaItem = producto.NaturalezaItem,
                ControlaStock = producto.ControlaStock,
                BodegaId = producto.BodegaId,
                Bodega = producto.Bodega,
                ProveedorId = producto.ProveedorId,
                StockActual = producto.StockActual,
                StockMinimo = producto.StockMinimo,
                StockObjetivo = producto.StockObjetivo,
                DiasEntregaProveedor = producto.DiasEntregaProveedor,
                CostoPromedio = producto.CostoPromedio,
                UnidadesVendidasUltimosTresMeses = resultado.UnidadesVendidasUltimosTresMeses,
                ImporteVentasUltimosTresMeses = resultado.ImporteVentasUltimosTresMeses,
                UnidadesCompradasUltimosTresMeses = resultado.UnidadesCompradasUltimosTresMeses,
                ImporteComprasUltimosTresMeses = resultado.ImporteComprasUltimosTresMeses,
                VariacionVentasPorcentual = resultado.VariacionVentasPorcentual,
                ProyeccionUnidades30Dias = resultado.ProyeccionUnidades30Dias,
                ProyeccionUnidades60Dias = resultado.ProyeccionUnidades60Dias,
                ProyeccionUnidades90Dias = resultado.ProyeccionUnidades90Dias,
                DiasCobertura = resultado.DiasCobertura,
                CantidadSugeridaCompra = resultado.CantidadSugerida,
                Tendencia = resultado.Tendencia,
                Recomendacion = resultado.Recomendacion,
                Confianza = resultado.Confianza
            };
        }).ToArray();

        var promedioVentasMensual = datos.PeriodosMensuales.Count == 0
            ? 0m
            : datos.PeriodosMensuales.Average(item => item.Ventas);
        var variacionPorMesCalendario = datos.PeriodosMensuales
            .GroupBy(item => item.Mes)
            .Where(grupo => grupo.Select(item => item.Anio).Distinct().Count() >= 2)
            .Select(grupo => new
            {
                Mes = grupo.Key,
                Anios = grupo.Select(item => item.Anio).Distinct().Count(),
                VentasPromedio = grupo.Average(item => item.Ventas),
                Variacion = Variacion(grupo.Average(item => item.Ventas), promedioVentasMensual)
            })
            .ToDictionary(item => item.Mes);
        var patronesEstacionales = variacionPorMesCalendario.Values
            .Where(item => Math.Abs(item.Variacion) >= 20m)
            .OrderByDescending(item => Math.Abs(item.Variacion))
            .Select(item => new PatronEstacionalResponse
            {
                Mes = item.Mes,
                Temporada = item.Variacion >= 20m ? "Alta recurrente" : "Baja recurrente",
                EventoCalendario = EventoCalendario(item.Mes) is { Length: > 0 } evento
                    ? evento
                    : $"Patrón recurrente de {NombreMes(item.Mes)}",
                VariacionVsPromedioPorcentual = item.Variacion,
                AniosObservados = item.Anios,
                Interpretacion = item.Variacion >= 20m
                    ? $"En {NombreMes(item.Mes)} se vendió en promedio {item.Variacion:N1}% más que el promedio mensual, en {item.Anios} años observados."
                    : $"En {NombreMes(item.Mes)} se vendió en promedio {Math.Abs(item.Variacion):N1}% menos que el promedio mensual, en {item.Anios} años observados."
            })
            .ToArray();
        var evolucionMensual = datos.PeriodosMensuales.Select(item =>
        {
            var variacion = Variacion(item.Ventas, promedioVentasMensual);
            variacionPorMesCalendario.TryGetValue(item.Mes, out var patron);
            return new AnalisisMensualResponse
            {
                Anio = item.Anio,
                Mes = item.Mes,
                Periodo = $"{NombreMes(item.Mes)} {item.Anio}",
                Ventas = item.Ventas,
                VentasProductos = item.VentasProductos,
                VentasServicios = item.VentasServicios,
                Compras = item.Compras,
                UnidadesVendidas = item.UnidadesVendidas,
                UnidadesCompradas = item.UnidadesCompradas,
                VariacionVsPromedioPorcentual = variacion,
                NivelActividad = variacion >= 20m ? "Flujo alto" : variacion <= -20m ? "Flujo bajo" : "Flujo habitual",
                EventoCalendario = EventoCalendario(item.Mes),
                PatronRecurrente = patron is not null && Math.Abs(patron.Variacion) >= 20m
            };
        }).ToArray();

        return new AnalisisPredictivoResponse
        {
            MesesHistoricos = mesesHistoricos,
            Desde = DateOnly.FromDateTime(inicio),
            Hasta = DateOnly.FromDateTime(finExclusivo.AddDays(-1)),
            VariacionVentasPorcentual = Variacion(datos.Actual.Ventas, datos.Anterior.Ventas),
            VariacionComprasPorcentual = Variacion(datos.Actual.Compras, datos.Anterior.Compras),
            TendenciaVentas = DescribirTendencia(Variacion(datos.Actual.Ventas, datos.Anterior.Ventas)),
            TendenciaCompras = DescribirTendencia(Variacion(datos.Actual.Compras, datos.Anterior.Compras)),
            EvolucionMensual = evolucionMensual,
            PatronesEstacionales = patronesEstacionales,
            MasVendidos = predicciones
                .Where(item => !EsServicio(item.NaturalezaItem))
                .OrderByDescending(item => item.UnidadesVendidasUltimosTresMeses)
                .ThenBy(item => item.Producto)
                .Take(limiteProductos)
                .ToArray(),
            ServiciosMasVendidos = predicciones
                .Where(item => EsServicio(item.NaturalezaItem))
                .OrderByDescending(item => item.ImporteVentasUltimosTresMeses)
                .ThenByDescending(item => item.UnidadesVendidasUltimosTresMeses)
                .ThenBy(item => item.Producto)
                .Take(limiteProductos)
                .ToArray(),
            MenorRotacion = predicciones
                .Where(item => item.StockActual > 0m)
                .OrderBy(item => item.UnidadesVendidasUltimosTresMeses)
                .ThenByDescending(item => item.StockActual)
                .Take(limiteProductos)
                .ToArray(),
            ReposicionSugerida = predicciones
                .Where(item => item.CantidadSugeridaCompra > 0m)
                .OrderBy(item => item.DiasCobertura - item.DiasEntregaProveedor)
                .ThenByDescending(item => item.CantidadSugeridaCompra)
                .Take(limiteProductos)
                .ToArray()
        };
    }

    private static decimal Variacion(decimal actual, decimal anterior)
    {
        if (anterior <= 0m) return actual > 0m ? 100m : 0m;
        return Math.Round((actual - anterior) / anterior * 100m, 2, MidpointRounding.AwayFromZero);
    }

    private static string DescribirTendencia(decimal variacion) =>
        variacion >= 5m ? "Crecimiento" : variacion <= -5m ? "Decrecimiento" : "Estable";

    private static string NombreMes(int mes) => mes is >= 1 and <= 12
        ? new[] { "", "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre" }[mes]
        : "mes desconocido";

    private static string EventoCalendario(int mes) => mes switch
    {
        1 => "Inicio de año",
        5 => "Día de la Madre (mes; fecha móvil)",
        12 => "Navidad y fin de año",
        _ => string.Empty
    };

    private static bool EsServicio(string? naturalezaItem) =>
        string.Equals(naturalezaItem, "Servicio", StringComparison.OrdinalIgnoreCase);

    private static DateTime HoraEcuador(DateTimeOffset utc)
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("America/Guayaquil"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
        return TimeZoneInfo.ConvertTime(utc, zone).DateTime;
    }
}
