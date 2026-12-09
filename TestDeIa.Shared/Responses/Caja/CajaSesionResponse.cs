namespace TestDeIa.Shared.Responses.Caja;

public sealed class CajaSesionResponse
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid UsuarioId { get; set; }
    public Guid? PuntoEmisionId { get; set; }
    public Guid? BodegaId { get; set; }
    public DateTimeOffset FechaApertura { get; set; }
    public DateTimeOffset? FechaCierre { get; set; }
    public decimal MontoApertura { get; set; }
    public decimal MontoInicial
    {
        get => MontoApertura;
        set => MontoApertura = value;
    }

    public decimal TotalVentasEfectivoCalculado { get; set; }
    public decimal TotalVentasTarjetaCalculado { get; set; }
    public decimal TotalVentasTransferenciaCalculado { get; set; }
    public decimal MontoFisicoEfectivoReal { get; set; }
    public decimal MontoFisicoTarjetaReal { get; set; }
    public decimal MontoFisicoTransferenciaReal { get; set; }
    public decimal EfectivoReportado { get; set; }
    public decimal TarjetaReportada { get; set; }
    public decimal TransferenciaReportada { get; set; }
    public decimal DiferenciaEfectivo { get; set; }
    public decimal DiferenciaTarjeta { get; set; }
    public decimal DiferenciaTransferencia { get; set; }
    public decimal Diferencia { get; set; }
    public decimal? MontoDeclaradoEfectivo { get; set; }
    public decimal? MontoDeclaradoTarjetas { get; set; }
    public decimal? MontoDeclaradoTransferencias { get; set; }
    public decimal? MontoDeclaradoOtros { get; set; }
    public decimal? MontoDeclaradoTotal { get; set; }
    public decimal MontoCalculadoEfectivo { get; set; }
    public decimal MontoCalculadoTarjetas { get; set; }
    public decimal MontoCalculadoTransferencias { get; set; }
    public decimal MontoCalculadoOtros { get; set; }
    public decimal MontoCalculadoTotal { get; set; }
    public decimal DiferenciaMonto { get; set; }
    public string? ObservacionesCierre { get; set; }
    public Guid? AsientoContableId { get; set; }
    public string EstadoCaja { get; set; } = string.Empty;
    public IReadOnlyCollection<CajaConteoDeclaradoResponse> DetallesCierre { get; set; } = [];
}

public sealed class CajaConteoDeclaradoResponse
{
    public string CodigoMedioPago { get; set; } = string.Empty;
    public decimal Denominacion { get; set; }
    public int Cantidad { get; set; }
    public decimal MontoDeclarado { get; set; }
}
