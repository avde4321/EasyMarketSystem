using TestDeIa.Application.Modules.Cobranza.Models;

namespace TestDeIa.Application.Modules.Cobranza.Ports.In;

public interface ICobranzaAvisoSender
{
    Task<CobranzaAvisoResultado> EnviarAsync(CobranzaAviso aviso, CancellationToken cancellationToken);
}
