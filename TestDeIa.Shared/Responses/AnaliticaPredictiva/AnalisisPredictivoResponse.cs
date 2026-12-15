namespace TestDeIa.Shared.Responses.AnaliticaPredictiva;

public sealed class AnalisisPredictivoResponse
{
    public int MesesHistoricos { get; set; }
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public decimal VariacionVentasPorcentual { get; set; }
    public decimal VariacionComprasPorcentual { get; set; }
    public string TendenciaVentas { get; set; } = string.Empty;
    public string TendenciaCompras { get; set; } = string.Empty;
    public IReadOnlyCollection<AnalisisMensualResponse> EvolucionMensual { get; set; } = [];
    public IReadOnlyCollection<PatronEstacionalResponse> PatronesEstacionales { get; set; } = [];
    public IReadOnlyCollection<ProductoPrediccionResponse> MasVendidos { get; set; } = [];
    public IReadOnlyCollection<ProductoPrediccionResponse> ServiciosMasVendidos { get; set; } = [];
    public IReadOnlyCollection<ProductoPrediccionResponse> MenorRotacion { get; set; } = [];
    public IReadOnlyCollection<ProductoPrediccionResponse> ReposicionSugerida { get; set; } = [];
}

public sealed class AnalisisMensualResponse
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public string Periodo { get; set; } = string.Empty;
    public decimal Ventas { get; set; }
    public decimal VentasProductos { get; set; }
    public decimal VentasServicios { get; set; }
    public decimal Compras { get; set; }
    public decimal UnidadesVendidas { get; set; }
    public decimal UnidadesCompradas { get; set; }
    public decimal VariacionVsPromedioPorcentual { get; set; }
    public string NivelActividad { get; set; } = string.Empty;
    public string? EventoCalendario { get; set; }
    public bool PatronRecurrente { get; set; }
}

public sealed class PatronEstacionalResponse
{
    public int Mes { get; set; }
    public string Temporada { get; set; } = string.Empty;
    public string EventoCalendario { get; set; } = string.Empty;
    public decimal VariacionVsPromedioPorcentual { get; set; }
    public int AniosObservados { get; set; }
    public string Interpretacion { get; set; } = string.Empty;
}

public sealed class ProductoPrediccionResponse
{
    public Guid ProductoId { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Producto { get; set; } = string.Empty;
    public string NaturalezaItem { get; set; } = string.Empty;
    public bool ControlaStock { get; set; }
    public Guid BodegaId { get; set; }
    public string Bodega { get; set; } = string.Empty;
    public Guid? ProveedorId { get; set; }
    public decimal StockActual { get; set; }
    public decimal StockMinimo { get; set; }
    public decimal StockObjetivo { get; set; }
    public int DiasEntregaProveedor { get; set; }
    public decimal CostoPromedio { get; set; }
    public decimal UnidadesVendidasUltimosTresMeses { get; set; }
    public decimal ImporteVentasUltimosTresMeses { get; set; }
    public decimal UnidadesCompradasUltimosTresMeses { get; set; }
    public decimal ImporteComprasUltimosTresMeses { get; set; }
    public decimal VariacionVentasPorcentual { get; set; }
    public decimal ProyeccionUnidades30Dias { get; set; }
    public decimal ProyeccionUnidades60Dias { get; set; }
    public decimal ProyeccionUnidades90Dias { get; set; }
    public decimal DiasCobertura { get; set; }
    public decimal CantidadSugeridaCompra { get; set; }
    public string Tendencia { get; set; } = string.Empty;
    public string Recomendacion { get; set; } = string.Empty;
    public string Confianza { get; set; } = string.Empty;
}
