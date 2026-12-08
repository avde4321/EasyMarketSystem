using System.Text;
using TestDeIa.Client.Services.Contabilidad;
using TestDeIa.Shared.Responses.Contabilidad;

namespace TestDeIa.Tests.Contabilidad;

public sealed class ContabilidadTxtExportTests
{
    [Fact]
    public void ExportIncludesStructuredJournalDetailsWithCsvEscapingAndUtf8Bom()
    {
        var content = Encoding.UTF8.GetString(ContabilidadTxtExport.FromAsientos(
        [
            new AsientoContableResponse
            {
                NumeroAsiento = "ASI-001",
                FechaContable = new DateTime(2026, 12, 6),
                Estado = "Posteado",
                ModuloOrigen = "Diario",
                Concepto = "Gasto; \"servicio\"",
                DocumentoSoporte = "FAC-001",
                Detalles =
                [
                    new AsientoDetalleResponse
                    {
                        CuentaCodigo = "5.1.01",
                        CuentaNombre = "Gastos generales",
                        Debe = 25.5m,
                        Haber = 0m
                    },
                    new AsientoDetalleResponse
                    {
                        CuentaCodigo = "1.1.01",
                        CuentaNombre = "Banco",
                        Debe = 0m,
                        Haber = 25.5m
                    }
                ]
            }
        ]));

        Assert.StartsWith("\uFEFF", content);
        Assert.Contains("NumeroAsiento;FechaContable;Estado;ModuloOrigen;Concepto;DocumentoSoporte;CuentaCodigo;CuentaNombre;Debe;Haber;SaldoAcumulado", content);
        Assert.Contains("ASI-001;2026-12-06;Posteado;Diario;\"Gasto; \"\"servicio\"\"\";FAC-001;5.1.01;Gastos generales;25.50;0.00;", content);
        Assert.Contains("ASI-001;2026-12-06;Posteado;Diario;\"Gasto; \"\"servicio\"\"\";FAC-001;1.1.01;Banco;0.00;25.50;", content);
    }
}
