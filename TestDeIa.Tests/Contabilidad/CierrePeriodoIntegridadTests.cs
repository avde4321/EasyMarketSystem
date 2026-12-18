using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TestDeIa.Application.Common;
using TestDeIa.Domain.Modules.Contabilidad.Enums;
using TestDeIa.Infrastructure.Adapters.Out.Contabilidad;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Infrastructure.Security;
using TestDeIa.Shared.Requests.Contabilidad;
using Xunit;

namespace TestDeIa.Tests.Contabilidad;

public sealed class CierrePeriodoIntegridadTests
{
    [Fact]
    public async Task CierreRechazaDescuadreYReaperturaExigeMotivoYRegistraAuditoria()
    {
        var company = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = company, UserId = Guid.NewGuid() };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        db.AsientosContables.Add(new AsientoContableEntity { Id = Guid.NewGuid(), EmpresaId = company,
            FechaContable = new DateTime(2026, 12, 1), Estado = EstadoAsientoContable.Posteado,
            Detalles = [new AsientoDetalleEntity { Id = Guid.NewGuid(), Debe = 10, Haber = 0 }] });
        await db.SaveChangesAsync();
        var repo = new EfContabilidadRepository(db, tenant, new CurrentUserAccessor(tenant));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.CerrarPeriodoFiscalAsync(new() { Anio = 2026, Mes = 12 }));
        db.AsientosContables.RemoveRange(db.AsientosContables);
        await db.SaveChangesAsync();
        await repo.CerrarPeriodoFiscalAsync(new() { Anio = 2026, Mes = 12 });
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ReabrirPeriodoAsync(new() { Anio = 2026, Mes = 12, Motivo = "" }));
        var reopened = await repo.ReabrirPeriodoAsync(new ReabrirPeriodoRequest { Anio = 2026, Mes = 12, Motivo = "Corrección autorizada" });
        Assert.False(reopened.EstaCerrado);
        Assert.Equal(company, (await db.AuditoriaForense.SingleAsync()).EmpresaId);
    }
}
