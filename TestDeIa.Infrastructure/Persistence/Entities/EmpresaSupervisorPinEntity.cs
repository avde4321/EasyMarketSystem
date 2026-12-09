namespace TestDeIa.Infrastructure.Persistence.Entities;

public sealed class EmpresaSupervisorPinEntity : ITenantEntity
{
    public Guid EmpresaId { get; set; }
    public Guid UsuarioSupervisorId { get; set; }
    public string PinHash { get; set; } = string.Empty;
    public DateTimeOffset CreadoAt { get; set; }
    public DateTimeOffset ActualizadoAt { get; set; }
}
