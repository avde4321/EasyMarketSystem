using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

// Captura comandos realmente emitidos por EF durante una ejecución autorizada.
internal sealed class DashboardSqlCapture : DbCommandInterceptor
{
    private readonly List<string> commands = [];

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Capture(command);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Capture(command);
        return ValueTask.FromResult(result);
    }

    private void Capture(DbCommand command)
    {
        if (!Regex.IsMatch(command.CommandText, @"^\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new InvalidOperationException("Solo se capturan consultas de lectura.");
        var parameters = command.Parameters.Cast<SqlParameter>().ToArray();
        var declarations = string.Join(", ", parameters.Select(p => $"{p.ParameterName} {TypeName(p)}"));
        var values = string.Join(", ", parameters.Select(p => $"{p.ParameterName} = {Literal(p.Value)}"));
        commands.Add("EXEC sys.sp_executesql " + Quote(command.CommandText) +
            (parameters.Length == 0 ? ";" : ", " + Quote(declarations) + ", " + values + ";"));
    }

    public Task WriteAsync(string path, Guid empresa, DateTimeOffset desde, DateTimeOffset hasta)
    {
        var sb = new StringBuilder("-- Generado desde comandos EF reales. Requiere DashboardGerencialV1 desplegado.\nSET NOCOUNT ON;\nSET STATISTICS IO ON;\nSET STATISTICS TIME ON;\nPRINT 'BEFORE EF';\n");
        foreach (var command in commands) sb.AppendLine(command);
        sb.AppendLine("PRINT 'AFTER SP';");
        sb.AppendLine($"DECLARE @Desde datetimeoffset(7) = {Quote(desde.ToString("O", CultureInfo.InvariantCulture))}, @Hasta datetimeoffset(7) = {Quote(hasta.ToString("O", CultureInfo.InvariantCulture))};");
        sb.AppendLine($"EXEC dbo.DashboardGerencialV1 @EmpresaId = '{empresa:D}', @Desde = @Desde, @Hasta = @Hasta, @ZonaHoraria = {Quote(TimeZoneInfo.Local.Id)}, @SoloResumen = 0, @ResumenCompleto = 1;");
        sb.AppendLine("SET STATISTICS IO OFF;\nSET STATISTICS TIME OFF;");
        return File.WriteAllTextAsync(path, sb.ToString(), new UTF8Encoding(true));
    }

    private static string Quote(string value) => "N'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
    private static string Literal(object? value) => value switch
    {
        null or DBNull => "NULL",
        string s => Quote(s), Guid g => Quote(g.ToString("D")),
        DateTimeOffset d => Quote(d.ToString("O", CultureInfo.InvariantCulture)),
        DateTime d => Quote(d.ToString("O", CultureInfo.InvariantCulture)),
        bool b => b ? "1" : "0", byte[] bytes => "0x" + Convert.ToHexString(bytes),
        IFormattable f when value is byte or short or int or long or decimal or double or float => f.ToString(null, CultureInfo.InvariantCulture),
        _ => throw new NotSupportedException("Tipo de parámetro no soportado para captura.")
    };

    private static string TypeName(SqlParameter p) => p.SqlDbType switch
    {
        System.Data.SqlDbType.NVarChar or System.Data.SqlDbType.VarChar or System.Data.SqlDbType.NChar or System.Data.SqlDbType.Char
            or System.Data.SqlDbType.VarBinary or System.Data.SqlDbType.Binary => $"{p.SqlDbType}({(p.Size < 0 ? "max" : Math.Max(1, p.Size).ToString(CultureInfo.InvariantCulture))})",
        System.Data.SqlDbType.Decimal => $"decimal({(p.Precision == 0 ? 18 : p.Precision)},{p.Scale})",
        System.Data.SqlDbType.DateTimeOffset or System.Data.SqlDbType.DateTime2 or System.Data.SqlDbType.Time => $"{p.SqlDbType}({p.Scale})",
        _ => p.SqlDbType.ToString()
    };
}
