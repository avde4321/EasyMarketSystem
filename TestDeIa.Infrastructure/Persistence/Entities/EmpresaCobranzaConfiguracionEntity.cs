namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class EmpresaCobranzaConfiguracionEntity : ITenantEntity
{
    public Guid EmpresaId { get; set; }
    public bool AutomatizacionHabilitada { get; set; }
    public int DiasAvisoPrevio { get; set; } = 3;
    public int DiasFrecuenciaMora { get; set; } = 7;
    public int DiasCreditoPorDefecto { get; set; } = 0;
    public int DiasVigenciaToken { get; set; } = 30;
    public bool EnviarEmail { get; set; } = true;
    public bool EnviarWhatsApp { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
