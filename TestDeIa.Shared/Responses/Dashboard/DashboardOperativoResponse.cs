namespace TestDeIa.Shared.Responses.Dashboard;

public sealed class DashboardOperativoResponse
{
    public DateTimeOffset Desde { get; set; }
    public DateTimeOffset Hasta { get; set; }
    public DashboardFinancialSummaryResponse Resumen { get; set; } = new();
    public decimal IngresosManualesCaja { get; set; }
    public decimal GastosCaja { get; set; }
    public decimal RetirosCaja { get; set; }
    public int AlertasStockTotal { get; set; }
    public IReadOnlyCollection<DashboardStockMinimoResponse> StockMinimo { get; set; } = [];
    public IReadOnlyCollection<DashboardProductividadUsuarioResponse> Productividad { get; set; } = [];
}

public sealed class DashboardStockMinimoResponse
{
    public string Producto { get; set; } = string.Empty;
    public string Bodega { get; set; } = string.Empty;
    public decimal Actual { get; set; }
    public decimal Minimo { get; set; }
}
