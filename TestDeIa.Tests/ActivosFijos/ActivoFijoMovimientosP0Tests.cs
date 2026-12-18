using Microsoft.EntityFrameworkCore;
using TestDeIa.Domain.Modules.ActivosFijos.Enums;
using TestDeIa.Infrastructure.Adapters.Out.ActivosFijos;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Requests.ActivosFijos;

namespace TestDeIa.Tests.ActivosFijos;

public sealed class ActivoFijoMovimientosP0Tests
{
    [Fact]
    public async Task MovementsAreTenantScopedAndDepreciationIsIdempotent()
    {
        var company = Guid.NewGuid();
        var other = Guid.NewGuid();
        var id = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = company };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new TestDeIaDbContext(options, tenant);
        db.ActivosFijos.Add(new ActivoFijoEntity { Id = id, EmpresaId = company, CodigoActivo = "AF-1", Nombre = "Equipo", FechaAdquisicion = new DateTime(2024, 1, 10), CostoInicial = 1200, ValorResidual = 120, VidaUtilAnios = 1, EstadoActivo = EstadoActivoFijo.Activo });
        await db.SaveChangesAsync();
        var service = new EfActivoFijoMovimientos(db, tenant);
        var actor = Guid.NewGuid();
        var request = new DepreciarActivoFijoRequest { Periodo = new DateOnly(2024, 2, 1) };
        var first = await service.DepreciarAsync(company, id, actor, request, default);
        var repeat = await service.DepreciarAsync(company, id, actor, request, default);
        Assert.NotNull(first);
        Assert.Equal(first.Id, repeat?.Id);
        Assert.Equal(1, await db.AuditoriaForense.CountAsync());
        tenant.EmpresaId = other;
        Assert.Null(await service.DepreciarAsync(other, id, actor, request, default));
        Assert.Equal(0, await db.Set<ActivoFijoMovimientoEntity>().CountAsync());
        tenant.EmpresaId = company;
        var baja = await service.DarBajaAsync(company, id, actor, new DarBajaActivoFijoRequest { Fecha = new DateOnly(2024, 3, 1), Motivo = "Retiro" }, default);
        Assert.Equal("Retiro", baja?.Motivo);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DarBajaAsync(company, id, actor, new DarBajaActivoFijoRequest { Fecha = new DateOnly(2024, 3, 1), Motivo = "Retiro" }, default));
        Assert.Equal(2, await db.AuditoriaForense.CountAsync());
    }
}
