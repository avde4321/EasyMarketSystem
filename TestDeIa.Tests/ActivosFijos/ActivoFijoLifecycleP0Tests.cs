using TestDeIa.Application.Modules.ActivosFijos.UseCases;
using TestDeIa.Domain.Modules.ActivosFijos.Enums;

namespace TestDeIa.Tests.ActivosFijos;

public sealed class ActivoFijoLifecycleP0Tests
{
    [Fact]
    public void MonthlyDepreciationIsConsecutiveAndCapsAtResidual()
    {
        var acquisition = new DateOnly(2025, 1, 10);
        var today = new DateOnly(2026, 3, 1);
        Assert.Equal(90m, ActivoFijoLifecycle.Calcular(EstadoActivoFijo.Activo, acquisition, 1200, 120, 1, new(2025, 2, 1), null, 0, today));
        Assert.Equal(90m, ActivoFijoLifecycle.Calcular(EstadoActivoFijo.Activo, acquisition, 1200, 120, 1, new(2026, 1, 1), new(2025, 12, 1), 990, today));
        Assert.Throws<InvalidOperationException>(() => ActivoFijoLifecycle.Calcular(EstadoActivoFijo.Activo, acquisition, 1200, 120, 1, new(2025, 4, 1), null, 0, today));
    }

    [Fact]
    public void DisposalRequiresValidStateDateAndReason()
    {
        var date = new DateOnly(2025, 1, 1);
        var today = new DateOnly(2026, 1, 1);
        Assert.Equal("Daño", ActivoFijoLifecycle.ValidarBaja(EstadoActivoFijo.Activo, date, today, null, " Daño ", today));
        Assert.Throws<InvalidOperationException>(() => ActivoFijoLifecycle.ValidarBaja(EstadoActivoFijo.DadoDeBaja, date, today, null, "Daño", today));
        Assert.Throws<InvalidOperationException>(() => ActivoFijoLifecycle.ValidarBaja(EstadoActivoFijo.Activo, date, today.AddDays(1), null, "Daño", today));
        Assert.Throws<InvalidOperationException>(() => ActivoFijoLifecycle.ValidarBaja(EstadoActivoFijo.Activo, date, today, null, "", today));
    }
}
