using System.Globalization;
using System.Text;
using TestDeIa.Shared.Responses.Contabilidad;

namespace TestDeIa.Client.Services.Contabilidad;

internal static class ContabilidadTxtExport
{
    private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);

    public static byte[] FromAsientos(IEnumerable<AsientoContableResponse> asientos) => Build(
        asientos.SelectMany(asiento => asiento.Detalles.Select(detalle => new ExportRow(
            asiento.NumeroAsiento,
            asiento.FechaContable,
            asiento.Estado,
            asiento.ModuloOrigen,
            asiento.Concepto,
            asiento.DocumentoSoporte,
            detalle.CuentaCodigo,
            detalle.CuentaNombre,
            detalle.Debe,
            detalle.Haber))));

    public static byte[] FromLibroDiario(IEnumerable<LibroDiarioLineaResponse> lineas) => Build(
        lineas.Select(linea => new ExportRow(
            linea.NumeroAsiento,
            linea.FechaContable,
            linea.Estado,
            linea.ModuloOrigen,
            linea.Concepto,
            linea.DocumentoSoporte,
            linea.CuentaCodigo,
            linea.CuentaNombre,
            linea.Debe,
            linea.Haber)));

    public static byte[] FromLibroMayor(
        string cuentaCodigo,
        string cuentaNombre,
        IEnumerable<LibroMayorMovimientoResponse> movimientos) => Build(
        movimientos.Select(movimiento => new ExportRow(
            movimiento.NumeroAsiento,
            movimiento.FechaContable,
            movimiento.Estado,
            movimiento.ModuloOrigen,
            movimiento.Concepto,
            movimiento.DocumentoSoporte,
            cuentaCodigo,
            cuentaNombre,
            movimiento.Debe,
            movimiento.Haber,
            movimiento.SaldoAcumulado)));

    public static string CreateFileName(string source) =>
        $"{source}_{DateTime.Now:yyyyMMdd_HHmmss}.txt";

    private static byte[] Build(IEnumerable<ExportRow> rows)
    {
        var content = new StringBuilder();
        content.AppendLine("NumeroAsiento;FechaContable;Estado;ModuloOrigen;Concepto;DocumentoSoporte;CuentaCodigo;CuentaNombre;Debe;Haber;SaldoAcumulado");
        foreach (var row in rows)
        {
            content.Append(Escape(row.NumeroAsiento)).Append(';')
                .Append(row.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(';')
                .Append(Escape(row.Estado)).Append(';')
                .Append(Escape(row.ModuloOrigen)).Append(';')
                .Append(Escape(row.Concepto)).Append(';')
                .Append(Escape(row.DocumentoSoporte)).Append(';')
                .Append(Escape(row.CuentaCodigo)).Append(';')
                .Append(Escape(row.CuentaNombre)).Append(';')
                .Append(row.Debe.ToString("0.00", CultureInfo.InvariantCulture)).Append(';')
                .Append(row.Haber.ToString("0.00", CultureInfo.InvariantCulture)).Append(';')
                .Append(row.SaldoAcumulado?.ToString("0.00", CultureInfo.InvariantCulture) ?? string.Empty)
                .AppendLine();
        }

        return Utf8WithBom.GetPreamble().Concat(Utf8WithBom.GetBytes(content.ToString())).ToArray();
    }

    private static string Escape(string? value)
    {
        value ??= string.Empty;
        return value.IndexOfAny([';', '"', '\r', '\n']) < 0
            ? value
            : $"\"{value.Replace("\"", "\"\"")}\"";
    }

    private sealed record ExportRow(
        string NumeroAsiento,
        DateTime FechaContable,
        string Estado,
        string ModuloOrigen,
        string Concepto,
        string? DocumentoSoporte,
        string CuentaCodigo,
        string CuentaNombre,
        decimal Debe,
        decimal Haber,
        decimal? SaldoAcumulado = null);
}
