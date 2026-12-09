namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class PortalClienteTokenEntity : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public Guid ClienteId { get; set; }
    public string TokenProtegido { get; set; } = string.Empty;
    public DateTimeOffset CreadoAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiraAt { get; set; }
    public DateTimeOffset? RevocadoAt { get; set; }
    public Guid? UsuarioCreacionId { get; set; }
}
