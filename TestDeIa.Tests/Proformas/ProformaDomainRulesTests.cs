using TestDeIa.Domain.Modules.Proformas.Enums;
using TestDeIa.Domain.Modules.Proformas.Services;

namespace TestDeIa.Tests.Proformas;

public sealed class ProformaDomainRulesTests
{
    [Theory]
    [InlineData(EstadoProforma.Borrador)]
    [InlineData(EstadoProforma.Pendiente)]
    public void NewProformaCanStartOnlyInDraftOrPending(EstadoProforma state)
    {
        Assert.Equal(state, ProformaRules.ParseCreateState((int)state));
    }

    [Theory]
    [InlineData(EstadoProforma.Facturada)]
    [InlineData(EstadoProforma.Anulada)]
    public void NewProformaCannotStartInTerminalState(EstadoProforma state)
    {
        Assert.Throws<InvalidOperationException>(() => ProformaRules.ParseCreateState((int)state));
    }

    [Fact]
    public void StateTransitionsAllowDraftToPendingAndRejectDirectInvoiceOrReopen()
    {
        Assert.Equal(EstadoProforma.Pendiente,
            ProformaRules.ResolveUpdateState(EstadoProforma.Borrador, (int)EstadoProforma.Pendiente));

        Assert.Throws<InvalidOperationException>(() =>
            ProformaRules.ResolveUpdateState(EstadoProforma.Pendiente, (int)EstadoProforma.Facturada));
        Assert.Throws<InvalidOperationException>(() =>
            ProformaRules.ResolveUpdateState(EstadoProforma.Pendiente, (int)EstadoProforma.Borrador));
        Assert.Throws<InvalidOperationException>(() =>
            ProformaRules.EnsureEditableStateTransition(EstadoProforma.Anulada, (int)EstadoProforma.Anulada));
    }

    [Fact]
    public void LineCalculationRoundsAmountsAndTotalsConsistently()
    {
        var line = ProformaRules.CalculateLine(Guid.NewGuid(), 2, 10.12345m, 1.001m, 15);
        var totals = ProformaRules.CalculateTotals([line]);

        Assert.Equal(2m, line.Cantidad);
        Assert.Equal(10.1235m, line.PrecioUnitario);
        Assert.Equal(1.001m, line.Descuento);
        Assert.Equal(19.2459m, line.Subtotal);
        Assert.Equal(2.8869m, line.ValorIva);
        Assert.Equal(19.2459m, totals.SubtotalSinImpuestos);
        Assert.Equal(2.8869m, totals.SubtotalIva);
        Assert.Equal(1.001m, totals.DescuentoTotal);
        Assert.Equal(22.1328m, totals.Total);
    }

    [Theory]
    [InlineData(0, 10, 0, 0)]
    [InlineData(1, 10, 10.01, 0)]
    [InlineData(1, 10, 0, 100.01)]
    public void InvalidLineValuesAreRejected(decimal quantity, decimal unitPrice, decimal discount, decimal taxRate)
    {
        Assert.Throws<InvalidOperationException>(() =>
            ProformaRules.CalculateLine(Guid.NewGuid(), quantity, unitPrice, discount, taxRate));
    }
}
