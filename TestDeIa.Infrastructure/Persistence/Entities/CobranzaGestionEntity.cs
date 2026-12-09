namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class CobranzaGestionEntity : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public Guid ClienteId { get; set; }
    public Guid FacturaId { get; set; }
    public string TipoGestion { get; set; } = string.Empty;
    public string? Etapa { get; set; }
    public string? Canal { get; set; }
    public string? ClaveIdempotencia { get; set; }
    public string Estado { get; set; } = "Registrada";
    public string? Resultado { get; set; }
    public DateTimeOffset FechaGestion { get; set; } = DateTimeOffset.UtcNow;
    public DateOnly? PromesaFechaPago { get; set; }
    public decimal? PromesaMonto { get; set; }
    public string? Observacion { get; set; }
    public Guid? UsuarioId { get; set; }
}
