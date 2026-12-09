using Microsoft.EntityFrameworkCore;
using TestDeIa.Domain.Modules.Caja.Entities;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;

namespace TestDeIa.Tests.Caja;

public sealed class Sprint6CajaTests
{
    [Fact]
    public void PagosCombinadosCubrenFacturaSinPermitirExcedente()
    {
        var pagos = new[] { new FacturaFormaPago("01", 10m), new FacturaFormaPago("19", 15m), new FacturaFormaPago("20", 5m, EsCredito: true) };
        Assert.True(FacturaPagoRules.CoversInvoiceTotal(30m, pagos));
        Assert.False(FacturaPagoRules.CoversInvoiceTotal(29m, pagos));
        Assert.False(FacturaPagoRules.CoversInvoiceTotal(30m, [new FacturaFormaPago("01", 0m)]));
    }

    [Fact]
    public void ArqueoCalculaFaltanteOSobranteSoloConValoresComparados()
    {
        Assert.Equal(-2.35m, CajaArqueoRules.CalcularDiferencia(97.65m, 100m));
        Assert.Equal(2m, CajaArqueoRules.CalcularDiferencia(102m, 100m));
    }

    [Fact]
    public async Task DetallesDeArqueoSeAislanPorEmpresa()
    {
        var empresaA = Guid.NewGuid();
        var empresaB = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"caja-tenant-{Guid.NewGuid():N}").Options;
        await using (var seed = new TestDeIaDbContext(options, new TenantContextAccessor { IsSystemContext = true }))
        {
            seed.CajaCierreDetalles.AddRange(
                new CajaCierreDetalleEntity { Id = Guid.NewGuid(), EmpresaId = empresaA, CajaSesionId = Guid.NewGuid(), CodigoMedioPago = "01", Denominacion = 20m, Cantidad = 2, MontoDeclarado = 40m },
                new CajaCierreDetalleEntity { Id = Guid.NewGuid(), EmpresaId = empresaB, CajaSesionId = Guid.NewGuid(), CodigoMedioPago = "01", Denominacion = 20m, Cantidad = 1, MontoDeclarado = 20m });
            await seed.SaveChangesAsync();
        }

        await using var tenantDb = new TestDeIaDbContext(options, new TenantContextAccessor { EmpresaId = empresaA });
        var visible = await tenantDb.CajaCierreDetalles.ToListAsync();
        Assert.Single(visible);
        Assert.Equal(empresaA, visible[0].EmpresaId);
    }
}
