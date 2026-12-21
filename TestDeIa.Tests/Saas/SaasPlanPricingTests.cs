using TestDeIa.Shared.Responses.Saas;

namespace TestDeIa.Tests.Saas;

public sealed class SaasPlanPricingTests
{
    [Theory]
    [InlineData("29.99", "4.50", "34.49")]
    [InlineData("89.99", "13.50", "103.49")]
    [InlineData("89.97", "13.50", "103.47")]
    [InlineData("0", "0", "0")]
    public void PricesIncludeRoundedVat(string basis, string vat, string total)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var amount = decimal.Parse(basis, culture);
        Assert.Equal(decimal.Parse(vat, culture), SaasPlanPricing.Iva(amount));
        Assert.Equal(decimal.Parse(total, culture), SaasPlanPricing.Total(amount));
    }
}
