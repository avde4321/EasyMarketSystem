namespace TestDeIa.Shared.Responses.Dashboard;

public sealed class DashboardComercialResponse
{
    public IReadOnlyCollection<DashboardTopProductoResponse> TopProductos { get; set; } = [];
    public IReadOnlyCollection<DashboardTopProductoResponse> TopServicios { get; set; } = [];
    public DashboardVentasComparativoResponse ComparativoInteranual { get; set; } = new();
    public IReadOnlyCollection<DashboardProductividadUsuarioResponse> ProductividadUsuarios { get; set; } = [];
}

public sealed class DashboardPrediccionResponse
{
    public IReadOnlyCollection<DashboardStockPredictionAlertResponse> AlertasPredictivas { get; set; } = [];
    public IReadOnlyCollection<DashboardEstrategiaNegocioResponse> EstrategiasNegocio { get; set; } = [];
}
