using Microsoft.EntityFrameworkCore;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Adapters.Out.Reporteria;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using Xunit;

namespace TestDeIa.Tests.Reporteria;

public sealed class ReporteVentasIntegridadTests
{
    [Fact]
    public async Task MargenExcluyeIvaYUsaCostoHistoricoDeLaLinea()
    {
        var company = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = company, UserId = Guid.NewGuid() };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        var date = DateTimeOffset.UtcNow;
        db.Facturas.Add(new FacturaEntity { Id = Guid.NewGuid(), EmpresaId = company, FechaEmision = date,
            Estado = FacturaEstado.AUTORIZADO, Subtotal = 100, IvaTotal = 15, Total = 115,
            Detalles = [new FacturaDetalleEntity { Id = Guid.NewGuid(), ProductoId = Guid.NewGuid(), Cantidad = 2,
                Subtotal = 100, IvaValor = 15, Total = 115, CostoHistoricoTotal = 60 }] });
        db.Facturas.Add(new FacturaEntity { Id = Guid.NewGuid(), EmpresaId = Guid.NewGuid(), FechaEmision = date,
            Estado = FacturaEstado.AUTORIZADO, Subtotal = 500, Total = 500 });
        await db.SaveChangesAsync();
        var report = await new EfReporteVentasRepository(db).GetVentasAsync(date.LocalDateTime.Date, date.LocalDateTime.Date);
        Assert.Equal(115m, report.Resumen.TotalVentas);
        Assert.Equal(60m, report.Resumen.CostoEstimado);
        Assert.Equal(40m, report.Resumen.MargenEstimado);
    }
}
