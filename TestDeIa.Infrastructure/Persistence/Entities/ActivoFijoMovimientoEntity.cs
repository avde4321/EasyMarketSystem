namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class ActivoFijoMovimientoEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid ActivoFijoId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public DateOnly? Periodo { get; set; }
    public DateOnly Fecha { get; set; }
    public decimal Importe { get; set; }
    public string? Motivo { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
