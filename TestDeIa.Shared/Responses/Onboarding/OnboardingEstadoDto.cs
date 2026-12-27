namespace TestDeIa.Shared.Responses.Onboarding;

public sealed record OnboardingPasoDto(string Codigo, string Titulo, string Descripcion, bool EsOpcional,
    bool Completado, string RutaDestino, string MensajeEstado);

public sealed record OnboardingEstadoDto(IReadOnlyList<OnboardingPasoDto> Pasos, bool OmitidoTemporalmente,
    bool Completado, DateTimeOffset? FechaCompletado, string? UltimoPasoVisto)
{
    public int PasosListos => Pasos.Count(x => x.Completado);
    public bool EsencialListo => Pasos.Where(x => !x.EsOpcional).All(x => x.Completado);
}
