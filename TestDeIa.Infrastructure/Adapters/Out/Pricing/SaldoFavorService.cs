using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Pricing.Ports.In;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Responses.Pricing;

namespace TestDeIa.Infrastructure.Adapters.Out.Pricing;

public sealed class SaldoFavorService(TestDeIaDbContext db, ITenantContextAccessor tenant) : ISaldoFavorService
{
    public async Task<SaldoFavorResponse> GetBalanceAsync(Guid clienteId, CancellationToken cancellationToken)
    {
        var empresaId = RequireCompany();
        if (clienteId == Guid.Empty) throw new InvalidOperationException("Selecciona un cliente válido.");
        var account = await db.SaldoFavorCuentas.AsNoTracking()
            .SingleOrDefaultAsync(x => x.EmpresaId == empresaId && x.ClienteId == clienteId, cancellationToken);
        var movements = await db.SaldoFavorMovimientos.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.ClienteId == clienteId)
            .OrderByDescending(x => x.CreatedAt).Take(50)
            .Select(x => new SaldoFavorMovimientoResponse(x.CreatedAt, x.Tipo,
                x.NotaCreditoId.HasValue ? $"NC {x.NotaCreditoId}" : x.FacturaId.HasValue ? $"Factura {x.FacturaId}" : string.Empty,
                x.Monto, x.SaldoPosterior)).ToListAsync(cancellationToken);
        return new(clienteId, account?.SaldoActual ?? 0m, movements);
    }

    /// <summary>Solo acredita NC autorizadas por SRI. La clave única por empresa hace idempotentes reintentos del worker.</summary>
    public async Task CreditAuthorizedCreditNoteAsync(Guid empresaId, Guid notaCreditoId, CancellationToken cancellationToken)
    {
        if (empresaId == Guid.Empty || notaCreditoId == Guid.Empty)
            throw new InvalidOperationException("La empresa y la nota de crédito son obligatorias.");
        var note = await db.ComprobanteCabecera.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.EmpresaId == empresaId && x.Id == notaCreditoId && x.TipoDocumentoId == "04" &&
                x.Estado == FacturaEstado.AUTORIZADO && !string.IsNullOrWhiteSpace(x.NumeroAutorizacion), cancellationToken)
            ?? throw new InvalidOperationException("El saldo a favor solo se acredita desde una nota de crédito autorizada por el SRI.");
        if (note.ComprobanteModificadoId is not Guid invoiceId || invoiceId == Guid.Empty)
            throw new InvalidOperationException("La nota de crédito no está vinculada a una factura fuente.");
        var clienteId = await db.Facturas.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.Id == invoiceId)
            .Select(x => (Guid?)x.ClienteId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("No se encontró la factura fuente de la nota de crédito.");
        var amount = Math.Round(note.Total, 2, MidpointRounding.AwayFromZero);
        if (amount <= 0) throw new InvalidOperationException("La nota de crédito no tiene un valor acreditable.");

        var currentTransaction = db.Database.CurrentTransaction;
        var ownsTransaction = currentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken)
            : null;
        var key = $"NC:{notaCreditoId:N}";
        var exists = await db.SaldoFavorMovimientos.IgnoreQueryFilters().AnyAsync(x =>
            x.EmpresaId == empresaId && x.ClaveIdempotencia == key, cancellationToken);
        if (exists)
        {
            if (ownsTransaction) await transaction!.CommitAsync(cancellationToken);
            return;
        }

        var account = await db.SaldoFavorCuentas.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.EmpresaId == empresaId && x.ClienteId == clienteId, cancellationToken);
        if (account is null)
        {
            account = new SaldoFavorCuentaEntity { EmpresaId = empresaId, ClienteId = clienteId };
            db.SaldoFavorCuentas.Add(account);
        }
        account.SaldoActual = Math.Round(account.SaldoActual + amount, 2, MidpointRounding.AwayFromZero);
        account.UpdatedAt = DateTimeOffset.UtcNow;
        db.SaldoFavorMovimientos.Add(new SaldoFavorMovimientoEntity
        {
            EmpresaId = empresaId, CuentaId = account.Id, ClienteId = clienteId, NotaCreditoId = notaCreditoId,
            Tipo = "AcreditacionNC", ClaveIdempotencia = key, Monto = amount, SaldoPosterior = account.SaldoActual
        });
        await db.SaveChangesAsync(cancellationToken);
        if (ownsTransaction) await transaction!.CommitAsync(cancellationToken);
    }

    private Guid RequireCompany() => tenant.EmpresaId is { } id && id != Guid.Empty
        ? id : throw new UnauthorizedAccessException("Selecciona una empresa activa.");
}
