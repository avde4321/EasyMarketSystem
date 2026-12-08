namespace TestDeIa.Shared.Responses.Contabilidad;

public sealed class LibroDiarioLineaResponse
{
    public Guid AsientoId { get; set; }
    public DateTime FechaContable { get; set; }
    public string NumeroAsiento { get; set; } = string.Empty;
    public string CuentaCodigo { get; set; } = string.Empty;
    public string CuentaNombre { get; set; } = string.Empty;
    public string Concepto { get; set; } = string.Empty;
    public string ModuloOrigen { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string? DocumentoSoporte { get; set; }
    public decimal Debe { get; set; }
    public decimal Haber { get; set; }
}
