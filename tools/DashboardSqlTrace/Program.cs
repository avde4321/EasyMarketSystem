using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TestDeIa.Infrastructure.Adapters.Out.Dashboard;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Tenancy;

// Explicit opt-in: this tool executes SELECTs against the configured database.
if (!args.Contains("--execute") || !Guid.TryParse(Environment.GetEnvironmentVariable("EASYMARKET_EMPRESA_ID"), out var empresaId)
    || empresaId == Guid.Empty || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("EASYMARKET_READONLY_CONNECTION")))
{
    Console.Error.WriteLine("Requiere --execute, EASYMARKET_EMPRESA_ID válido y EASYMARKET_READONLY_CONNECTION (cuenta SQL de solo lectura).");
    return 1;
}

var tenant = new TenantContextAccessor { EmpresaId = empresaId, IsSystemContext = false, IsPlatformOwner = false };
var trace = new SqlTrace(args.Contains("--include-parameters"));
var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
    .UseSqlServer(Environment.GetEnvironmentVariable("EASYMARKET_READONLY_CONNECTION")!)
    .AddInterceptors(trace).Options;
try
{
    using var db = new TestDeIaDbContext(options, tenant);
    var repo = new EfDashboardAnalyticsRepository(db);
    var now = DateTimeOffset.Now;
    var start = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, now.Offset);
    var end = start.AddMonths(1);
    var ct = CancellationToken.None;
    Console.WriteLine("-- Resumen financiero");
    await repo.GetResumenMensualAsync(start, end, ct);
    Console.WriteLine("-- Ventas del mes para insights");
    await repo.GetTotalVentasAsync(start, end, ct);
    Console.WriteLine("-- Top productos");
    await repo.GetTopProductosVendidosAsync(start, end, 5, ct);
    Console.WriteLine("-- Top servicios");
    await repo.GetTopServiciosVendidosAsync(start, end, 5, ct);
    Console.WriteLine("-- Historial para predicción");
    await repo.GetConsumoHistoricoAsync(start.AddDays(-60), end, 15, ct);
    Console.WriteLine("-- Comparativo interanual");
    await repo.GetTotalVentasAsync(start.AddYears(-1), end.AddYears(-1), ct);
    Console.WriteLine("-- Productividad");
    await repo.GetProductividadUsuariosAsync(start, end, 8, ct);
    return 0;
}
catch (Exception ex)
{
    // Do not print connection strings or provider messages, which may contain credentials.
    Console.Error.WriteLine($"No se completó la consulta ({ex.GetType().Name}). Revise acceso, permisos y esquema localmente.");
    return 2;
}

sealed class SqlTrace(bool includeValues) : DbCommandInterceptor
{
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Console.WriteLine();
        foreach (DbParameter p in command.Parameters)
        {
            var value = includeValues ? " = " + Convert.ToString(p.Value, CultureInfo.InvariantCulture) : "";
            Console.WriteLine($"-- {p.ParameterName} ({p.DbType}, size {p.Size}){value}");
        }
        Console.WriteLine(command.CommandText);
        Console.WriteLine(";");
        return ValueTask.FromResult(result);
    }
}
