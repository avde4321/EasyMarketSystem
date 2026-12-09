namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class EmpresaAlertaConfiguracionEntity : ITenantEntity
{
    public Guid EmpresaId { get; set; }
    public int CertificadoAvisoDias { get; set; } = 30;
    public int SriPendienteHoras { get; set; } = 2;
    public int RetencionPlazoDias { get; set; } = 5;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
