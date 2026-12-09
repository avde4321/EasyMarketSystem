namespace TestDeIa.Shared.Responses.Cobranza;

public sealed record CobranzaConfiguracionResponse(
    bool AutomatizacionHabilitada,
    int DiasAvisoPrevio,
    int DiasFrecuenciaMora,
    int DiasCreditoPorDefecto,
    int DiasVigenciaToken,
    bool EnviarEmail,
    bool EnviarWhatsApp);
