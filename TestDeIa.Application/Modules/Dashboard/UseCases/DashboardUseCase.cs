using TestDeIa.Application.Modules.Dashboard.Ports.In;
using TestDeIa.Application.Modules.Dashboard.Ports.Out;
using TestDeIa.Domain.Modules.Dashboard.Entities;
using TestDeIa.Shared.Responses.Dashboard;

namespace TestDeIa.Application.Modules.Dashboard.UseCases;

public sealed class DashboardUseCase : IDashboardUseCase
{
    private readonly IDashboardAnalyticsRepository dashboardAnalyticsRepository;
    private readonly IInventarioPredictivoService inventarioPredictivoService;

    public DashboardUseCase(
        IDashboardAnalyticsRepository dashboardAnalyticsRepository,
        IInventarioPredictivoService inventarioPredictivoService)
    {
        this.dashboardAnalyticsRepository = dashboardAnalyticsRepository;
        this.inventarioPredictivoService = inventarioPredictivoService;
    }

    public async Task<DashboardOperativoResponse> GetOperativoAsync(Guid empresaId, CancellationToken cancellationToken = default)
    {
        if (empresaId == Guid.Empty) throw new ArgumentException("Se requiere una empresa activa.", nameof(empresaId));
        var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-5));
        var desde = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, now.Offset);
        var hasta = desde.AddMonths(1);
        var resumenTask = dashboardAnalyticsRepository.GetResumenMensualAsync(desde, hasta, cancellationToken);
        var signalsTask = dashboardAnalyticsRepository.GetOperationalSignalsAsync(empresaId, desde, hasta, cancellationToken);
        var productivityTask = dashboardAnalyticsRepository.GetProductividadUsuariosAsync(desde, hasta, 8, cancellationToken);
        await Task.WhenAll(resumenTask, signalsTask, productivityTask);
        var resumen = await resumenTask;
        var result = await signalsTask;
        result.Desde = desde;
        result.Hasta = hasta;
        result.Resumen = new DashboardFinancialSummaryResponse
        {
            TotalVentasFacturadas = resumen.TotalVentasFacturadas, VentasInventario = resumen.VentasInventario,
            IngresosPorServicios = resumen.IngresosPorServicios, TotalComprasRegistradas = resumen.TotalComprasRegistradas,
            MargenGananciaEstimado = resumen.MargenGananciaEstimado
        };
        result.Productividad = await productivityTask;
        return result;
    }

    public async Task<DashboardFinancialSummaryResponse> GetResumenAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.Now;
        var start = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, now.Offset);
        var r = await dashboardAnalyticsRepository.GetResumenMensualAsync(start, start.AddMonths(1), cancellationToken);
        return new() { TotalVentasFacturadas = r.TotalVentasFacturadas, VentasInventario = r.VentasInventario,
            IngresosPorServicios = r.IngresosPorServicios, TotalComprasRegistradas = r.TotalComprasRegistradas,
            MargenGananciaEstimado = r.MargenGananciaEstimado };
    }

    public Task<DashboardOverviewResponse> GetOverviewAsync(CancellationToken cancellationToken = default) => BuildOverviewAsync(true, cancellationToken);
    public Task<DashboardOverviewResponse> GetInsightsAsync(CancellationToken cancellationToken = default) => BuildOverviewAsync(false, cancellationToken);

    private async Task<DashboardOverviewResponse> BuildOverviewAsync(bool fullSummary, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.Now;
        var periodoInicio = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, now.Offset);
        var periodoFin = periodoInicio.AddMonths(1);
        var periodoInteranualInicio = periodoInicio.AddYears(-1);
        var periodoInteranualFin = periodoFin.AddYears(-1);
        var periodoPrediccionInicio = periodoInicio.AddDays(-60);

        var resumenTask = fullSummary
            ? dashboardAnalyticsRepository.GetResumenMensualAsync(periodoInicio, periodoFin, cancellationToken)
            : GetSalesSummaryAsync(periodoInicio, periodoFin, cancellationToken);
        var productosTask = dashboardAnalyticsRepository.GetTopProductosVendidosAsync(periodoInicio, periodoFin, 5, cancellationToken);
        var serviciosTask = dashboardAnalyticsRepository.GetTopServiciosVendidosAsync(periodoInicio, periodoFin, 5, cancellationToken);
        var historialTask = dashboardAnalyticsRepository.GetConsumoHistoricoAsync(periodoPrediccionInicio, periodoFin, 15, cancellationToken);
        var anteriorTask = GetTotalVentasSeguroAsync(periodoInteranualInicio, periodoInteranualFin, cancellationToken);
        var productividadTask = GetProductividadUsuariosSeguroAsync(periodoInicio, periodoFin, 8, cancellationToken);
        await Task.WhenAll(resumenTask, productosTask, serviciosTask, historialTask, anteriorTask, productividadTask);
        var resumen = await resumenTask;
        var topProductos = await productosTask;
        var topServicios = await serviciosTask;
        var historial = await historialTask;
        var alertas = await inventarioPredictivoService.PredecirAlertasAsync(historial, cancellationToken);
        var ventasInteranual = await anteriorTask;
        var productividad = await productividadTask;

        return new DashboardOverviewResponse
        {
            ResumenFinanciero = new DashboardFinancialSummaryResponse
            {
                TotalVentasFacturadas = resumen.TotalVentasFacturadas,
                VentasInventario = resumen.VentasInventario,
                IngresosPorServicios = resumen.IngresosPorServicios,
                TotalComprasRegistradas = resumen.TotalComprasRegistradas,
                MargenGananciaEstimado = resumen.MargenGananciaEstimado
            },
            TopProductos = topProductos.Select(MapTopProducto).ToArray(),
            TopServicios = topServicios.Select(MapTopProducto).ToArray(),
            AlertasPredictivas = alertas.Select(MapAlerta).ToArray(),
            ComparativoInteranual = new DashboardVentasComparativoResponse
            {
                MesActual = resumen.TotalVentasFacturadas,
                MismoMesAnioAnterior = ventasInteranual,
                PorcentajeVariacion = CalculateVariation(resumen.TotalVentasFacturadas, ventasInteranual)
            },
            ProductividadUsuarios = productividad,
            EstrategiasNegocio = BuildEstrategias(topProductos, alertas)
        };
    }

    private async Task<DashboardResumenFinanciero> GetSalesSummaryAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct) =>
        new() { TotalVentasFacturadas = await dashboardAnalyticsRepository.GetTotalVentasAsync(from, to, ct) };

    public Task<DashboardCajeroOverviewResponse> GetCajeroOverviewAsync(Guid usuarioId, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.Now;
        var periodoInicio = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset);
        var periodoFin = periodoInicio.AddDays(1);

        return dashboardAnalyticsRepository.GetCajeroOverviewAsync(usuarioId, periodoInicio, periodoFin, cancellationToken);
    }

    public Task<DashboardBodegueroOverviewResponse> GetBodegueroOverviewAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.Now;
        var diaInicio = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset);
        var diaFin = diaInicio.AddDays(1);
        var mesInicio = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, now.Offset);
        var mesFin = mesInicio.AddMonths(1);

        return dashboardAnalyticsRepository.GetBodegueroOverviewAsync(diaInicio, diaFin, mesInicio, mesFin, cancellationToken);
    }

    private async Task<decimal> GetTotalVentasSeguroAsync(
        DateTimeOffset periodoInicio,
        DateTimeOffset periodoFin,
        CancellationToken cancellationToken)
    {
        try
        {
            return await dashboardAnalyticsRepository.GetTotalVentasAsync(periodoInicio, periodoFin, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return 0m;
        }
    }

    private async Task<IReadOnlyCollection<DashboardProductividadUsuarioResponse>> GetProductividadUsuariosSeguroAsync(
        DateTimeOffset periodoInicio,
        DateTimeOffset periodoFin,
        int take,
        CancellationToken cancellationToken)
    {
        try
        {
            return await dashboardAnalyticsRepository.GetProductividadUsuariosAsync(periodoInicio, periodoFin, take, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Array.Empty<DashboardProductividadUsuarioResponse>();
        }
    }

    private static DashboardTopProductoResponse MapTopProducto(DashboardTopProducto producto)
    {
        return new DashboardTopProductoResponse
        {
            ProductoId = producto.ProductoId,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CantidadVendida = producto.CantidadVendida,
            TotalVendido = producto.TotalVendido,
            CostoEstimado = producto.CostoEstimado,
            MargenEstimado = producto.MargenEstimado
        };
    }

    private static DashboardStockPredictionAlertResponse MapAlerta(DashboardAlertaPredictivaStock alerta)
    {
        return new DashboardStockPredictionAlertResponse
        {
            ProductoId = alerta.ProductoId,
            BodegaId = alerta.BodegaId,
            CodigoProducto = alerta.CodigoProducto,
            NombreProducto = alerta.NombreProducto,
            BodegaNombre = alerta.BodegaNombre,
            StockActual = alerta.StockActual,
            StockMinimo = alerta.StockMinimo,
            ConsumoPromedioDiario = alerta.ConsumoPromedioDiario,
            TendenciaConsumo = alerta.TendenciaConsumo,
            DiasStockEstimados = alerta.DiasStockEstimados,
            FechaProbableQuiebre = alerta.FechaProbableQuiebre,
            Riesgo = alerta.Riesgo
        };
    }

    private static decimal CalculateVariation(decimal actual, decimal anterior)
    {
        if (anterior == 0m)
        {
            return actual > 0m ? 100m : 0m;
        }

        return Math.Round(((actual - anterior) / anterior) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    private static IReadOnlyCollection<DashboardEstrategiaNegocioResponse> BuildEstrategias(
        IReadOnlyCollection<DashboardTopProducto> topProductos,
        IReadOnlyCollection<DashboardAlertaPredictivaStock> alertas)
    {
        var estrategias = new List<DashboardEstrategiaNegocioResponse>();

        foreach (var alerta in alertas.Where(current => current.Riesgo is "Critico" or "Alto").Take(3))
        {
            estrategias.Add(new DashboardEstrategiaNegocioResponse
            {
                Titulo = "Producto con bajo stock y alta rotacion",
                Detalle = $"{alerta.NombreProducto} esta en riesgo en {alerta.BodegaNombre}. Reordenar o transferir inventario.",
                Severidad = alerta.Riesgo
            });
        }

        foreach (var producto in topProductos.Where(current => current.MargenEstimado > 0m).Take(2))
        {
            estrategias.Add(new DashboardEstrategiaNegocioResponse
            {
                Titulo = "Promocionar producto rentable",
                Detalle = $"{producto.Nombre} mantiene margen estimado de {producto.MargenEstimado:C2}. Conviene sostener exposicion comercial.",
                Severidad = "Info"
            });
        }

        if (estrategias.Count == 0)
        {
            estrategias.Add(new DashboardEstrategiaNegocioResponse
            {
                Titulo = "Operacion estable",
                Detalle = "No hay alertas criticas ni oportunidades extraordinarias con la data disponible.",
                Severidad = "Info"
            });
        }

        return estrategias;
    }
}
