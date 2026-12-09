namespace TestDeIa.Infrastructure.Persistence.Entities;

/// <summary>Detalle declarado por el cajero; se conserva separado del cálculo generado por el servidor.</summary>
public sealed class CajaCierreDetalleEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid CajaSesionId { get; set; }
    public string CodigoMedioPago { get; set; } = string.Empty;
    public decimal Denominacion { get; set; }
    public int Cantidad { get; set; }
    public decimal MontoDeclarado { get; set; }
}
