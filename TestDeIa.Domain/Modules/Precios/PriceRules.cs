namespace TestDeIa.Domain.Modules.Precios;

public static class PriceRules
{
    public static decimal ResolveTierPrice(decimal basePrice, IEnumerable<(decimal MinimumQuantity, decimal UnitPrice)> tiers, decimal quantity)
    {
        if (basePrice < 0 || quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        var tier = tiers.Where(x => x.MinimumQuantity > 0 && x.MinimumQuantity <= quantity && x.UnitPrice >= 0)
            .OrderByDescending(x => x.MinimumQuantity).FirstOrDefault();
        return tier.MinimumQuantity > 0 ? tier.UnitPrice : basePrice;
    }

    public static decimal CalculatePromotionDiscount(decimal eligibleSubtotal, decimal benefit, bool isPercent, int repetitions)
    {
        if (eligibleSubtotal <= 0 || benefit <= 0 || repetitions <= 0) return 0m;
        var discount = isPercent
            ? eligibleSubtotal * Math.Min(benefit, 100m) / 100m
            : benefit * repetitions;
        return Math.Round(Math.Clamp(discount, 0m, eligibleSubtotal), 2, MidpointRounding.AwayFromZero);
    }

    public static bool CanConsumeWallet(decimal balance, decimal requested, decimal invoiceTotal) =>
        balance >= 0 && requested >= 0 && requested <= balance && requested <= invoiceTotal;
}
