namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class EmpresaOnboardingEntity : ITenantEntity
{
    public Guid EmpresaId { get; set; }
    public bool OmitidoTemporalmente { get; set; }
    public DateTimeOffset? FechaOmitido { get; set; }
    public bool Completado { get; set; }
    public DateTimeOffset? FechaCompletado { get; set; }
    public string? UltimoPasoVisto { get; set; }
    public DateTimeOffset ActualizadoAt { get; set; }
    public Guid? UsuarioActualizacionId { get; set; }
}
