namespace TestDeIa.Shared.Requests.Hardware;

/// <summary>Contrato portable para el agente local ESC/POS opcional del terminal POS.</summary>
public sealed class EscPosTicketRequest
{
    public string NumeroDocumento { get; set; } = string.Empty;
    public DateTimeOffset Fecha { get; set; }
    public string Cliente { get; set; } = string.Empty;
    public IReadOnlyCollection<EscPosTicketLine> Lineas { get; set; } = [];
    public IReadOnlyCollection<EscPosPaymentLine> Pagos { get; set; } = [];
    public decimal Total { get; set; }
    public decimal EfectivoRecibido { get; set; }
    public decimal Vuelto { get; set; }
    public bool AbrirGaveta { get; set; } = true;
}

public sealed class EscPosTicketLine
{
    public string Descripcion { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public decimal Total { get; set; }
}

public sealed class EscPosPaymentLine
{
    public string MedioPago { get; set; } = string.Empty;
    public decimal Monto { get; set; }
    public string? Referencia { get; set; }
}
