using TestDeIa.Shared.Requests.Auditoria;

namespace TestDeIa.Shared.Requests.Proformas;

public sealed class AnularProformaRequest
{
    public AutorizarAccionRequest? AutorizacionSupervisor { get; set; }
}
