using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Modules.Dashboard.Ports.Out;
using TestDeIa.Domain.Modules.Dashboard.Entities;
using TestDeIa.Infrastructure.Adapters.Out.Dashboard;
using TestDeIa.Infrastructure.Persistence;

internal static class DashboardBenchmark
{
    public static async Task<int> RunAsync(TestDeIaDbContext db, Guid empresaId)
    {
        var now = DateTimeOffset.Now;
        var desde = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, now.Offset);
        var hasta = desde.AddMonths(1);
        await db.Database.OpenConnectionAsync();
        var connection = (SqlConnection)db.Database.GetDbConnection();
        var messages = new List<string>();
        void OnMessage(object sender, SqlInfoMessageEventArgs e) => messages.Add(e.Message);
        connection.InfoMessage += OnMessage;
        try
        {
            await using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SET STATISTICS IO ON; SET STATISTICS TIME ON;";
                await cmd.ExecuteNonQueryAsync();
            }
            var repo = new EfDashboardAnalyticsRepository(db, new TestDeIa.Infrastructure.Persistence.Tenancy.TenantContextAccessor { EmpresaId = empresaId });
            Console.WriteLine($"Empresa: {empresaId}; período: {desde:O} / {hasta:O}; EF secuencial vs SP, sin caché.");
            bool equal = true;
            for (int i = 1; i <= 3; i++)
            {
                DashboardGerencialDatos? before = null, after = null;
                async Task Measure(string name, Func<Task<DashboardGerencialDatos>> run, Action<DashboardGerencialDatos> save)
                {
                    messages.Clear();
                    var sw = Stopwatch.StartNew();
                    var data = await run();
                    sw.Stop();
                    save(data);
                    Console.WriteLine($"{i} {name}: {sw.Elapsed.TotalMilliseconds:F1} ms; filas lógicas de salida {1 + data.Productos.Count + data.Servicios.Count + data.Productividad.Count + data.Historial.Count + data.Historial.Sum(x => x.ConsumosDiarios.Count)}");
                    foreach (var message in messages) Console.WriteLine(message);
                }
                Task<DashboardGerencialDatos> Ef() => DashboardGerencialReferencia.CargarAsync(repo, desde, hasta, true, false, CancellationToken.None);
                Task<DashboardGerencialDatos> Sp() => repo.GetGerencialSqlAsync(empresaId, desde, hasta, true, false, 30, CancellationToken.None);
                if (i % 2 == 1)
                {
                    await Measure("BEFORE EF", Ef, x => before = x);
                    await Measure("AFTER SP", Sp, x => after = x);
                }
                else
                {
                    await Measure("AFTER SP", Sp, x => after = x);
                    await Measure("BEFORE EF", Ef, x => before = x);
                }
                var matches = Compare(before!, after!);
                equal &= matches;
                Console.WriteLine($"Equivalencia de datos de entrada: {matches}");
            }
            return equal ? 0 : 3;
        }
        finally
        {
            connection.InfoMessage -= OnMessage;
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "SET STATISTICS IO OFF; SET STATISTICS TIME OFF;";
            try { await cmd.ExecuteNonQueryAsync(); } finally { await db.Database.CloseConnectionAsync(); }
        }
    }

    private static bool Compare(DashboardGerencialDatos a, DashboardGerencialDatos b)
    {
        static object Summary(DashboardGerencialDatos x) => (x.Resumen.TotalVentasFacturadas, x.Resumen.VentasInventario,
            x.Resumen.IngresosPorServicios, x.Resumen.TotalComprasRegistradas, x.Resumen.MargenGananciaEstimado, x.VentasAnterior);
        static object[] Top(IEnumerable<DashboardTopProducto> xs) => xs.OrderBy(x => x.ProductoId).ThenBy(x => x.Codigo)
            .Select(x => (object)(x.ProductoId, x.Codigo, x.Nombre, x.CantidadVendida, x.TotalVendido, x.CostoEstimado, x.MargenEstimado)).ToArray();
        static object[] Users(DashboardGerencialDatos x) => x.Productividad.OrderBy(u => u.UsuarioId)
            .Select(u => (object)(u.UsuarioId, u.Usuario, u.Comprobantes, u.TotalVentas)).ToArray();
        static object[] History(DashboardGerencialDatos x) => x.Historial.OrderBy(h => h.ProductoId).ThenBy(h => h.BodegaId)
            .Select(h => (object)(h.ProductoId, h.BodegaId, h.CodigoProducto, h.NombreProducto, h.BodegaNombre,
                h.StockActual, h.StockMinimo, h.CostoPromedio)).Concat(x.Historial.OrderBy(h => h.ProductoId).ThenBy(h => h.BodegaId)
            .SelectMany(h => h.ConsumosDiarios.OrderBy(d => d.Fecha).Select(d => (object)(h.ProductoId, h.BodegaId, d.Fecha, d.Cantidad)))).ToArray();
        bool summary = Summary(a).Equals(Summary(b));
        bool products = Top(a.Productos).SequenceEqual(Top(b.Productos));
        bool services = Top(a.Servicios).SequenceEqual(Top(b.Servicios));
        bool users = Users(a).SequenceEqual(Users(b));
        bool history = History(a).SequenceEqual(History(b));
        Console.WriteLine($"Resumen={summary}, productos={products}, servicios={services}, usuarios={users}, historial={history}");
        return summary && products && services && users && history;
    }
}
