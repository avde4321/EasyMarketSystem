using TestDeIa.Shared.Responses.Empresa;
using Xunit;

namespace TestDeIa.Tests.Empresa;

public sealed class PreparacionEmpresaTests
{
    [Fact]
    public void RequiereCertificadoPuntoYDocumentosDelAmbienteActivo()
    {
        var point = Guid.NewGuid();
        var company = new EmpresaResponse { RazonSocial = "Empresa", Ruc = "123", DireccionMatriz = "Centro",
            AmbienteSri = "1", TieneCertificadoConfigurado = true,
            PuntosEmision = [new EmpresaPuntoEmisionResponse { Id = point, IsDefault = true }] };
        var numbers = new[] { "01", "03", "04", "07" }.Select(code => new NumeracionResponse
            { PuntoEmisionId = point, AmbienteSri = "1", CodigoDocumento = code }).ToArray();
        Assert.True(PreparacionEmpresa.Evaluar(company, numbers).ConfiguracionCompleta);
        numbers[0].AmbienteSri = "2";
        Assert.False(PreparacionEmpresa.Evaluar(company, numbers).ConfiguracionCompleta);
        company.TieneCertificadoConfigurado = false;
        Assert.False(PreparacionEmpresa.Evaluar(company, numbers).CertificadoConfigurado);
    }
}
