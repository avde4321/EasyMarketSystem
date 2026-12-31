using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Modules.Dashboard.Ports.Out;
using TestDeIa.Domain.Modules.Dashboard.Entities;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Shared.Responses.Dashboard;

namespace TestDeIa.Infrastructure.Adapters.Out.Dashboard;

public sealed class DashboardSqlOptions
{
    public bool Enabled { get; set; }
    public int CacheSeconds { get; set; } = 30;
    public int CommandTimeoutSeconds { get; set; } = 30;
}

internal static class DashboardGerencialSqlReader
{
    private sealed record Stock(Guid Producto, Guid Bodega, string Codigo, string Nombre, string BodegaNombre,
        decimal Actual, decimal Minimo, decimal Costo);

    public static async Task<DashboardGerencialDatos> ReadWidgetAsync(TestDeIaDbContext db, Guid empresaId,
        DateTimeOffset desde, DateTimeOffset hasta, bool prediccion, int timeout, CancellationToken ct)
    {
        if (empresaId == Guid.Empty || hasta <= desde) throw new ArgumentException("Empresa o período inválido.");
        var connection = db.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened) await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "dbo.DashboardWidgetsV1";
            command.CommandType = CommandType.StoredProcedure;
            command.CommandTimeout = Math.Clamp(timeout, 1, 120);
            Add(command, "@EmpresaId", DbType.Guid, empresaId);
            Add(command, "@Desde", DbType.DateTimeOffset, desde);
            Add(command, "@Hasta", DbType.DateTimeOffset, hasta);
            Add(command, "@ZonaHoraria", DbType.String, TimeZoneInfo.Local.Id, 128);
            Add(command, "@Prediccion", DbType.Boolean, prediccion);
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (!prediccion)
            {
                if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("Resumen comercial ausente.");
                var resumen = new DashboardResumenFinanciero { TotalVentasFacturadas = reader.GetDecimal(0) };
                var anterior = reader.GetDecimal(1);
                var productos = await ReadTopAsync(reader, ct);
                var servicios = await ReadTopAsync(reader, ct);
                await NextAsync(reader, ct);
                var usuarios = new List<DashboardProductividadUsuarioResponse>();
                while (await reader.ReadAsync(ct)) usuarios.Add(new()
                {
                    UsuarioId = reader.GetGuid(0), Usuario = reader.GetString(1),
                    Comprobantes = checked((int)reader.GetInt64(2)), TotalVentas = reader.GetDecimal(3)
                });
                return new(resumen, anterior, productos, servicios, usuarios, []);
            }
            var stock = new List<Stock>();
            while (await reader.ReadAsync(ct)) stock.Add(new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.GetDecimal(5), reader.GetDecimal(6), reader.GetDecimal(7)));
            await NextAsync(reader, ct);
            var daily = new Dictionary<(Guid, Guid), List<ConsumoDiarioHistorico>>();
            while (await reader.ReadAsync(ct))
            {
                var key = (reader.GetGuid(0), reader.GetGuid(1));
                if (!daily.TryGetValue(key, out var list)) daily[key] = list = [];
                list.Add(new() { Fecha = DateOnly.FromDateTime(reader.GetDateTime(2)), Cantidad = reader.GetDecimal(3) });
            }
            var historial = stock.Select(s => new ProductoBodegaConsumoHistorico
            {
                ProductoId = s.Producto, BodegaId = s.Bodega, CodigoProducto = s.Codigo, NombreProducto = s.Nombre,
                BodegaNombre = s.BodegaNombre, StockActual = s.Actual, StockMinimo = s.Minimo, CostoPromedio = s.Costo,
                ConsumosDiarios = daily.GetValueOrDefault((s.Producto, s.Bodega)) ?? []
            }).ToArray();
            return new(new(), 0, [], [], [], historial);
        }
        finally { if (opened) await db.Database.CloseConnectionAsync(); }
    }

    public static async Task<DashboardGerencialDatos> ReadAsync(TestDeIaDbContext db, Guid empresaId,
        DateTimeOffset desde, DateTimeOffset hasta, bool completo, bool soloResumen, int timeout, CancellationToken ct)
    {
        if (empresaId == Guid.Empty || hasta <= desde) throw new ArgumentException("Empresa o período inválido.");
        var connection = db.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened) await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "dbo.DashboardGerencialV1";
            command.CommandType = CommandType.StoredProcedure;
            command.CommandTimeout = Math.Clamp(timeout, 1, 120);
            Add(command, "@EmpresaId", DbType.Guid, empresaId);
            Add(command, "@Desde", DbType.DateTimeOffset, desde);
            Add(command, "@Hasta", DbType.DateTimeOffset, hasta);
            Add(command, "@ZonaHoraria", DbType.String, TimeZoneInfo.Local.Id, 128);
            Add(command, "@SoloResumen", DbType.Boolean, soloResumen);
            Add(command, "@ResumenCompleto", DbType.Boolean, completo);
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("Resumen SQL ausente.");
            var resumen = new DashboardResumenFinanciero
            {
                TotalVentasFacturadas = reader.GetDecimal(0), VentasInventario = reader.GetDecimal(1),
                IngresosPorServicios = reader.GetDecimal(2), TotalComprasRegistradas = reader.GetDecimal(3),
                MargenGananciaEstimado = reader.GetDecimal(4)
            };
            var anterior = reader.GetDecimal(5);
            if (soloResumen) return new(resumen, anterior, [], [], [], []);
            var productos = await ReadTopAsync(reader, ct);
            var servicios = await ReadTopAsync(reader, ct);
            await NextAsync(reader, ct);
            var usuarios = new List<DashboardProductividadUsuarioResponse>();
            while (await reader.ReadAsync(ct)) usuarios.Add(new()
            {
                UsuarioId = reader.GetGuid(0), Usuario = reader.GetString(1),
                Comprobantes = checked((int)reader.GetInt64(2)), TotalVentas = reader.GetDecimal(3)
            });
            await NextAsync(reader, ct);
            var stock = new List<Stock>();
            while (await reader.ReadAsync(ct)) stock.Add(new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.GetDecimal(5), reader.GetDecimal(6), reader.GetDecimal(7)));
            await NextAsync(reader, ct);
            var daily = new Dictionary<(Guid, Guid), List<ConsumoDiarioHistorico>>();
            while (await reader.ReadAsync(ct))
            {
                var key = (reader.GetGuid(0), reader.GetGuid(1));
                if (!daily.TryGetValue(key, out var list)) daily[key] = list = [];
                list.Add(new() { Fecha = DateOnly.FromDateTime(reader.GetDateTime(2)), Cantidad = reader.GetDecimal(3) });
            }
            var historial = stock.Select(s => new ProductoBodegaConsumoHistorico
            {
                ProductoId = s.Producto, BodegaId = s.Bodega, CodigoProducto = s.Codigo, NombreProducto = s.Nombre,
                BodegaNombre = s.BodegaNombre, StockActual = s.Actual, StockMinimo = s.Minimo, CostoPromedio = s.Costo,
                ConsumosDiarios = daily.GetValueOrDefault((s.Producto, s.Bodega)) ?? []
            }).ToArray();
            return new(resumen, anterior, productos, servicios, usuarios, historial);
        }
        finally { if (opened) await db.Database.CloseConnectionAsync(); }
    }

    private static async Task<List<DashboardTopProducto>> ReadTopAsync(DbDataReader reader, CancellationToken ct)
    {
        await NextAsync(reader, ct);
        var result = new List<DashboardTopProducto>();
        while (await reader.ReadAsync(ct)) result.Add(new()
        {
            ProductoId = reader.GetGuid(0), Codigo = reader.GetString(1), Nombre = reader.GetString(2),
            CantidadVendida = reader.GetDecimal(3), TotalVendido = reader.GetDecimal(4),
            CostoEstimado = reader.GetDecimal(5), MargenEstimado = reader.GetDecimal(6)
        });
        return result;
    }

    private static async Task NextAsync(DbDataReader reader, CancellationToken ct)
    {
        if (!await reader.NextResultAsync(ct)) throw new InvalidOperationException("Contrato SQL del dashboard incompleto.");
    }

    private static void Add(DbCommand command, string name, DbType type, object value, int? size = null)
    {
        var p = command.CreateParameter();
        p.ParameterName = name; p.DbType = type; p.Value = value;
        if (type == DbType.DateTimeOffset) p.Scale = 7;
        if (size.HasValue) p.Size = size.Value;
        command.Parameters.Add(p);
    }
}
