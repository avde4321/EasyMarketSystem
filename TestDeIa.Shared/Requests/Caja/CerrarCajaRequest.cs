using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Caja;

public sealed class CerrarCajaRequest
{
    public IReadOnlyCollection<CajaConteoDeclaradoRequest> Conteos { get; set; } = [];
    [Range(0, 999999999, ErrorMessage = "El monto fisico en efectivo debe ser positivo.")]
    public decimal MontoFisicoEfectivoReal { get; set; }

    [Range(0, 999999999, ErrorMessage = "El monto fisico en tarjeta debe ser positivo.")]
    public decimal MontoFisicoTarjetaReal { get; set; }

    [Range(0, 999999999, ErrorMessage = "El monto fisico en transferencia debe ser positivo.")]
    public decimal MontoFisicoTransferenciaReal { get; set; }

    [Range(0, 999999999, ErrorMessage = "El monto fisico en otros debe ser positivo.")]
    public decimal MontoFisicoOtrosReal { get; set; }

    public string? ObservacionesCierre { get; set; }
}

public sealed class CajaConteoDeclaradoRequest
{
    [Required, StringLength(2, MinimumLength = 2)]
    public string CodigoMedioPago { get; set; } = "01";
    [Range(0, 1000000)] public decimal Denominacion { get; set; }
    [Range(0, 1000000)] public int Cantidad { get; set; }
    [Range(0, 999999999)] public decimal MontoDeclarado { get; set; }
}
