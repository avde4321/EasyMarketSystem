using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Adapters.Out.Pricing;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Pricing;

public sealed class SaldoFavorServiceTests
{
    [Fact]
    public async Task AuthorizedCreditNoteCreditsWalletOnceEvenWhenWorkerRetries()
    {
        var empresaId = Guid.NewGuid();
        var clienteId = Guid.NewGuid();
        var facturaId = Guid.NewGuid();
        var noteId = Guid.NewGuid();
        var tenant = new TenantContextAccessor { IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"wallet-credit-{Guid.NewGuid():N}")
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        await db.Database.EnsureCreatedAsync();
        db.EmpresasEmisoras.Add(new EmpresaEmisoraEntity
        {
            Id = empresaId, OwnerUserId = Guid.NewGuid(), RazonSocial = "Empresa prueba", Ruc = "0991111111001",
            DireccionMatriz = "Guayaquil", Establecimiento = "001", PuntoEmision = "001", AmbienteSri = "1", TipoEmision = "1"
        });
        db.Facturas.Add(new FacturaEntity
        {
            Id = facturaId, EmpresaId = empresaId, ClienteId = clienteId, BodegaId = Guid.NewGuid(), UsuarioId = Guid.NewGuid(),
            Secuencial = 1, Establecimiento = "001", PuntoEmision = "001", RucEmisor = "0991111111001", RazonSocialEmisor = "Empresa prueba",
            DireccionMatrizEmisor = "Guayaquil", AmbienteSri = "1", TipoEmision = "1", ClienteTipoIdentificacion = "04",
            ClienteIdentificacion = "0992222222001", ClienteNombre = "Cliente", FormaPago = "Efectivo", FormaPagoSriCodigo = "01",
            ClaveAcceso = new string('1', 49), Estado = FacturaEstado.AUTORIZADO, FechaEmision = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow
        });
        db.ComprobanteCabecera.Add(new ComprobanteCabeceraEntity
        {
            Id = noteId, EmpresaId = empresaId, TipoDocumentoId = "04", ComprobanteModificadoId = facturaId,
            Estado = FacturaEstado.AUTORIZADO, NumeroAutorizacion = "autorizacion-prueba", Total = 25m,
            Secuencial = 1, Establecimiento = "001", PuntoEmision = "001", RucEmisor = "0991111111001",
            RazonSocialEmisor = "Empresa prueba", DireccionMatrizEmisor = "Guayaquil", AmbienteSri = "1", TipoEmision = "1",
            ClienteTipoIdentificacion = "04", ClienteIdentificacion = "0992222222001", ClienteNombre = "Cliente",
            ClaveAcceso = new string('2', 49), FechaEmision = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new SaldoFavorService(db, tenant);
        await service.CreditAuthorizedCreditNoteAsync(empresaId, noteId, default);
        await service.CreditAuthorizedCreditNoteAsync(empresaId, noteId, default);

        var account = await db.SaldoFavorCuentas.IgnoreQueryFilters().SingleAsync(x => x.EmpresaId == empresaId && x.ClienteId == clienteId);
        Assert.Equal(25m, account.SaldoActual);
        Assert.Equal(1, await db.SaldoFavorMovimientos.IgnoreQueryFilters().CountAsync(x => x.EmpresaId == empresaId && x.NotaCreditoId == noteId));
    }
}
