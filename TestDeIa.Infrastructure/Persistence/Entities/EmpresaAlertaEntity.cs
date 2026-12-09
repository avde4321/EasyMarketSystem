using TestDeIa.Domain.Modules.Alertas;

namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class EmpresaAlertaEntity : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public string Clave { get; set; } = string.Empty;
    public string Severidad { get; set; } = nameof(AlertaSeverity.Advertencia);
    public string Modulo { get; set; } = string.Empty;
    public Guid? ReferenciaId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Detalle { get; set; } = string.Empty;
    public string Enlace { get; set; } = string.Empty;
    public string Estado { get; set; } = nameof(AlertaState.Activa);
    public DateTimeOffset DetectadaAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UltimaEvaluacionAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RevisadaAt { get; set; }
}
