namespace TestDeIa.Shared.Requests.Cobranza;

public sealed record GuardarCobranzaConfiguracionRequest(
    bool AutomatizacionHabilitada,
    int DiasAvisoPrevio,
    int DiasFrecuenciaMora,
    int DiasCreditoPorDefecto,
    int DiasVigenciaToken,
    bool EnviarEmail,
    bool EnviarWhatsApp);
