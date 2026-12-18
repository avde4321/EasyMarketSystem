using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TestDeIa.Infrastructure.Adapters.Out.Inventario;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Requests.Inventario;
using TestDeIa.Tests.Saas;

namespace TestDeIa.Tests.Inventario;

[Collection("SaasSql")]
public sealed class TransferenciaSqlConcurrenciaTests
{
    [SqlQuotaFact]
    public async Task RecepcionesConcurrentesNoDuplicanKardex()
    {
        await using var fixture = await SaasQuotaSqlConcurrencyTests.Fixture.CreateAsync();
        var company = fixture.Company;
        var origin = Guid.NewGuid(); var destination = Guid.NewGuid(); var product = Guid.NewGuid();
        var transfer = Guid.NewGuid(); var detail = Guid.NewGuid();
        try
        {
            await using (var db = fixture.Open())
            {
                db.Bodegas.AddRange(new BodegaEntity { Id = origin, EmpresaId = company, Codigo = "O", Nombre = "Origen", IsActive = true },
                    new BodegaEntity { Id = destination, EmpresaId = company, Codigo = "D", Nombre = "Destino", IsActive = true });
                db.Productos.Add(new ProductoEntity { Id = product, EmpresaId = company, Codigo = "P", Nombre = "Producto", ControlaStock = true, IsActive = true, CostoPromedio = 5 });
                db.ProductosBodega.AddRange(new ProductoBodegaEntity { EmpresaId = company, ProductoId = product, BodegaId = origin, StockActual = 0 },
                    new ProductoBodegaEntity { EmpresaId = company, ProductoId = product, BodegaId = destination, StockActual = 0 });
                db.TransferenciasInventario.Add(new TransferenciaInventarioEntity { Id = transfer, EmpresaId = company, BodegaOrigenId = origin,
                    BodegaDestinoId = destination, Estado = "EnTransito", FechaEmision = DateTimeOffset.UtcNow, MotivoTraslado = "Prueba",
                    Detalles = [new TransferenciaInventarioDetalleEntity { Id = detail, ProductoId = product, CantidadEnviada = 10, CostoUnitario = 5 }] });
                await db.SaveChangesAsync();
            }
            await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
            {
                await using var db = fixture.Open();
                var tenant = new TenantContextAccessor { EmpresaId = company, UserId = Guid.NewGuid() };
                var repo = new EfInventarioRepository(db, tenant, NullLogger<EfInventarioRepository>.Instance);
                await repo.RecibirTransferenciaAsync(transfer, new RecepcionTransferenciaInventarioRequest
                    { Detalles = [new() { DetalleId = detail, CantidadRecibida = 10 }] });
            }));
            await using var verify = fixture.Open();
            Assert.Equal(1, await verify.KardexMovimientos.CountAsync(x => x.TransferenciaInventarioId == transfer));
            Assert.Equal(10m, await verify.ProductosBodega.Where(x => x.ProductoId == product && x.BodegaId == destination).Select(x => x.StockActual).SingleAsync());
        }
        finally
        {
            await using var db = fixture.Open();
            await db.KardexMovimientos.Where(x => x.EmpresaId == company && x.TransferenciaInventarioId == transfer).ExecuteDeleteAsync();
            await db.TransferenciasInventario.Where(x => x.EmpresaId == company && x.Id == transfer).ExecuteDeleteAsync();
            await db.ProductosBodega.Where(x => x.EmpresaId == company && x.ProductoId == product).ExecuteDeleteAsync();
            await db.Productos.Where(x => x.EmpresaId == company && x.Id == product).ExecuteDeleteAsync();
            await db.Bodegas.Where(x => x.EmpresaId == company && (x.Id == origin || x.Id == destination)).ExecuteDeleteAsync();
        }
    }
}
