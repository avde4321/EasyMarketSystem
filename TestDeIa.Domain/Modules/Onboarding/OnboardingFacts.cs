namespace TestDeIa.Domain.Modules.Onboarding;

public sealed record OnboardingFacts(bool DatosFiscales, bool PuntoYSecuenciales, bool CertificadoVigente,
    bool CertificadoProximoAVencer, bool Inventario, bool CanalEnvio, bool PrimerDocumento, bool Logo = false);
