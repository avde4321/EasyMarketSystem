namespace TestDeIa.Shared.Responses.Empresa;

public sealed record PreparacionEmpresa(bool Datos, bool CertificadoConfigurado, bool Punto, bool NumeracionCompleta)
{
    // Configuración local; no acredita autorización ni conectividad con el SRI.
    public bool ConfiguracionCompleta => Datos && CertificadoConfigurado && Punto && NumeracionCompleta;

    public static PreparacionEmpresa Evaluar(EmpresaResponse empresa, IReadOnlyCollection<NumeracionResponse> numeros)
    {
        var puntos = empresa.PuntosEmision.Where(p => p.Id != Guid.Empty).ToArray();
        var ambiente = empresa.AmbienteSri;
        return new(!string.IsNullOrWhiteSpace(empresa.RazonSocial) && !string.IsNullOrWhiteSpace(empresa.Ruc)
            && !string.IsNullOrWhiteSpace(empresa.DireccionMatriz), empresa.TieneCertificadoConfigurado,
            puntos.Any(p => p.IsDefault), puntos.Length > 0 && puntos.All(p =>
                new[] { "01", "03", "04", "07" }.All(doc => numeros.Any(n => n.PuntoEmisionId == p.Id &&
                    n.AmbienteSri == ambiente && n.CodigoDocumento == doc && n.UltimoSecuencial is >= 0 and < 999999999))));
    }
}
