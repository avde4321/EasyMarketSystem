using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using TestDeIa.Infrastructure.Adapters.Out.Inventario;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Requests.Inventario;

namespace TestDeIa.Tests.Inventario;

public sealed class TransferenciaIntegridadTests
{
    [Fact]
    public async Task RecepcionParcialEsAcumulativaYReversionDevuelveSoloPendiente()
    {
        var empresa = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = empresa, UserId = Guid.NewGuid() };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        var origen = new BodegaEntity { Id = Guid.NewGuid(), EmpresaId = empresa, Nombre = "Origen", Codigo = "1", IsActive = true };
        var destino = new BodegaEntity { Id = Guid.NewGuid(), EmpresaId = empresa, Nombre = "Destino", Codigo = "2", IsActive = true };
        var producto = new ProductoEntity { Id = Guid.NewGuid(), EmpresaId = empresa, Codigo = "P", Nombre = "Producto", ControlaStock = true, CostoPromedio = 5 };
        var transfer = new TransferenciaInventarioEntity { Id = Guid.NewGuid(), EmpresaId = empresa, BodegaOrigenId = origen.Id, BodegaDestinoId = destino.Id, Estado = "EnTransito", FechaEmision = DateTimeOffset.UtcNow };
        var detail = new TransferenciaInventarioDetalleEntity { Id = Guid.NewGuid(), ProductoId = producto.Id, CantidadEnviada = 10, CostoUnitario = 5 };
        transfer.Detalles.Add(detail);
        db.Bodegas.AddRange(origen, destino); db.Productos.Add(producto); db.TransferenciasInventario.Add(transfer);
        db.ProductosBodega.AddRange(new ProductoBodegaEntity { EmpresaId = empresa, ProductoId = producto.Id, BodegaId = origen.Id, StockActual = 2, RowVersion = [1] },
            new ProductoBodegaEntity { EmpresaId = empresa, ProductoId = producto.Id, BodegaId = destino.Id, StockActual = 0, RowVersion = [1] });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var repo = new EfInventarioRepository(db, tenant, NullLogger<EfInventarioRepository>.Instance);
        var request = new RecepcionTransferenciaInventarioRequest { Detalles = [new() { DetalleId = detail.Id, CantidadRecibida = 4 }] };
        Assert.Equal("EnTransito", (await repo.RecibirTransferenciaAsync(transfer.Id, request))?.Estado);
        await repo.RecibirTransferenciaAsync(transfer.Id, request);
        Assert.Equal(1, await db.KardexMovimientos.CountAsync());
        Assert.Equal("CerradoParcial", (await repo.RevertirTransferenciaAsync(transfer.Id, new() { Motivo = "Diferencia" }))?.Estado);
        await repo.RevertirTransferenciaAsync(transfer.Id, new() { Motivo = "Diferencia" });
        var stocks = await db.ProductosBodega.AsNoTracking().ToDictionaryAsync(x => x.BodegaId, x => x.StockActual);
        Assert.Equal(8, stocks[origen.Id]); Assert.Equal(4, stocks[destino.Id]);
        Assert.Equal(2, await db.KardexMovimientos.CountAsync());
        var count = new ConteoInventarioEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresa, BodegaId = origen.Id, Estado = "Abierto", RowVersion = [1],
            Detalles = [new ConteoInventarioDetalleEntity { Id = Guid.NewGuid(), EmpresaId = empresa, ProductoId = producto.Id, StockTeorico = 10, CantidadContada = 9 }]
        };
        db.ConteosInventario.Add(count);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.AprobarConteoInventarioAsync(count.Id, tenant.UserId!.Value));
        Assert.Equal("Abierto", (await repo.GetConteoInventarioAsync(count.Id))?.Estado);
        tenant.EmpresaId = Guid.NewGuid();
        Assert.Null(await repo.GetTransferenciaByIdAsync(transfer.Id));
    }
}
