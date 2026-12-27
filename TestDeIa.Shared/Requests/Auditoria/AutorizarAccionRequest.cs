namespace TestDeIa.Shared.Requests.Auditoria;

public sealed class AutorizarAccionRequest
{
    public Guid PinId { get; set; }
    public Guid SupervisorUsuarioId { get; set; }
    public string Pin { get; set; } = string.Empty;
}
