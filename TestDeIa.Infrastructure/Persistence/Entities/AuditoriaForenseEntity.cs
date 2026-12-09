namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class AuditoriaForenseEntity : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid UsuarioEjecutorId { get; set; }
    public Guid UsuarioAutorizadorId { get; set; }
    public string Accion { get; set; } = string.Empty;
    public string Entidad { get; set; } = string.Empty;
    public Guid? EntidadId { get; set; }
    public string? ValoresAntesJson { get; set; }
    public string? ValoresDespuesJson { get; set; }
    public string? DireccionIp { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public DateTimeOffset FechaUtc { get; set; }
}
