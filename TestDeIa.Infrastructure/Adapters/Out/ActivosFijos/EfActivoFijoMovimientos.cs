using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.ActivosFijos.Ports.Out;
using TestDeIa.Application.Modules.ActivosFijos.UseCases;
using TestDeIa.Domain.Modules.ActivosFijos.Enums;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.ActivosFijos;
using TestDeIa.Shared.Responses.ActivosFijos;

namespace TestDeIa.Infrastructure.Adapters.Out.ActivosFijos;

public sealed class EfActivoFijoMovimientos(TestDeIaDbContext db, ITenantContextAccessor tenant) : IActivoFijoMovimientos
{
    public Task<MovimientoActivoFijoResponse?> DepreciarAsync(Guid empresaId, Guid id, Guid usuarioId, DepreciarActivoFijoRequest request, CancellationToken ct) =>
        ExecuteAsync(empresaId, id, usuarioId, request.Periodo, null, ct);

    public Task<MovimientoActivoFijoResponse?> DarBajaAsync(Guid empresaId, Guid id, Guid usuarioId, DarBajaActivoFijoRequest request, CancellationToken ct) =>
        ExecuteAsync(empresaId, id, usuarioId, null, request, ct);

    private async Task<MovimientoActivoFijoResponse?> ExecuteAsync(Guid empresaId, Guid id, Guid usuarioId, DateOnly? periodo, DarBajaActivoFijoRequest? baja, CancellationToken ct)
    {
        if (empresaId == Guid.Empty || tenant.EmpresaId != empresaId || usuarioId == Guid.Empty)
            throw new InvalidOperationException("Se requiere empresa y usuario autenticados.");
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        // Serialize lifecycle requests for the same asset before reading its history.
        var assets = db.Database.IsSqlServer()
            ? db.ActivosFijos.FromSqlInterpolated($"SELECT * FROM [ActivosFijos] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id} AND [EmpresaId] = {empresaId}")
            : db.ActivosFijos.AsQueryable();
        var asset = await assets.SingleOrDefaultAsync(x => x.Id == id && x.EmpresaId == empresaId, ct);
        if (asset is null) return null;
        var history = await db.Set<ActivoFijoMovimientoEntity>().Where(x => x.EmpresaId == empresaId && x.ActivoFijoId == id && x.Tipo == "Depreciacion").ToListAsync(ct);
        var last = history.Select(x => x.Periodo).Max();
        var total = history.Sum(x => x.Importe);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var acquired = DateOnly.FromDateTime(asset.FechaAdquisicion);
        var before = asset.EstadoActivo;
        var movement = new ActivoFijoMovimientoEntity { Id = Guid.NewGuid(), EmpresaId = empresaId, ActivoFijoId = id, UsuarioId = usuarioId, CreatedAt = DateTimeOffset.UtcNow };
        if (periodo.HasValue)
        {
            var existing = history.FirstOrDefault(x => x.Periodo == periodo);
            if (existing is not null) return Map(existing);
            var amount = ActivoFijoLifecycle.Calcular(asset.EstadoActivo, acquired, asset.CostoInicial, asset.ValorResidual, asset.VidaUtilAnios, periodo.Value, last, total, today);
            movement.Tipo = "Depreciacion"; movement.Periodo = periodo; movement.Fecha = periodo.Value; movement.Importe = amount;
            if (total + amount >= asset.CostoInicial - asset.ValorResidual) asset.EstadoActivo = EstadoActivoFijo.DepreciadoTotal;
        }
        else
        {
            var request = baja ?? throw new InvalidOperationException("Falta la solicitud de baja.");
            movement.Motivo = ActivoFijoLifecycle.ValidarBaja(asset.EstadoActivo, acquired, request.Fecha, last, request.Motivo, today);
            movement.Tipo = "Baja"; movement.Fecha = request.Fecha; movement.Importe = asset.CostoInicial - total;
            asset.EstadoActivo = EstadoActivoFijo.DadoDeBaja;
        }
        asset.UpdatedAt = DateTimeOffset.UtcNow;
        db.Add(movement);
        db.AuditoriaForense.Add(new AuditoriaForenseEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresaId, UsuarioEjecutorId = usuarioId, UsuarioAutorizadorId = usuarioId,
            Accion = movement.Tipo + "ActivoFijo", Entidad = "ActivoFijo", EntidadId = id,
            ValoresAntesJson = JsonSerializer.Serialize(new { Estado = before.ToString(), Acumulado = total }),
            ValoresDespuesJson = JsonSerializer.Serialize(new { movement.Periodo, movement.Fecha, movement.Importe, movement.Motivo, Estado = asset.EstadoActivo.ToString() }),
            CorrelationId = movement.Id.ToString("N"), FechaUtc = movement.CreatedAt
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return Map(movement);
    }

    private static MovimientoActivoFijoResponse Map(ActivoFijoMovimientoEntity x) => new(x.Id, x.Tipo, x.Periodo, x.Fecha, x.Importe, x.Motivo, x.UsuarioId);
}
