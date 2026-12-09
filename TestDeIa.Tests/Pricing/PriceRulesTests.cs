using TestDeIa.Domain.Modules.Precios;

namespace TestDeIa.Tests.Pricing;

public sealed class PriceRulesTests
{
    [Fact]
    public void ResolvesHighestApplicableVolumeTier()
    {
        var price = PriceRules.ResolveTierPrice(10m, [(5m, 9m), (20m, 8m), (10m, 8.5m)], 12m);
        Assert.Equal(8.5m, price);
    }

    [Fact]
    public void PromotionDiscountIsRoundedAndCannotExceedEligibleSubtotal()
    {
        Assert.Equal(10m, PriceRules.CalculatePromotionDiscount(10m, 150m, true, 1));
        Assert.Equal(6m, PriceRules.CalculatePromotionDiscount(10m, 3m, false, 2));
    }

    [Theory]
    [InlineData(20, 10, 20, true)]
    [InlineData(20, 21, 30, false)]
    [InlineData(20, 10, 9, false)]
    [InlineData(-1, 1, 10, false)]
    public void WalletConsumptionCannotOverdrawBalanceOrInvoice(decimal balance, decimal requested, decimal total, bool expected) =>
        Assert.Equal(expected, PriceRules.CanConsumeWallet(balance, requested, total));
}
