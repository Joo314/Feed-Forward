namespace FeedForward.BLL.Helpers;

// SRS BR-02 (the only place prices are computed). Percents are given as stored, e.g. 10 = 10 %, 2.75 = 2.75 %.
//   DeliveryShare = round(M·d, 2), PlatformShare = round(M·f, 2)  (MidpointRounding.AwayFromZero)
//   Subtotal = M + DeliveryShare + PlatformShare
//   Total = ceiling((Subtotal + c) / (1 − p) × 100) / 100        (rounded up to the piastre)
//   GatewayFee = Total − Subtotal
public static class PricingCalculator
{
    public static PriceBreakdown Calculate(decimal mealsTotal, decimal deliveryPercent, decimal platformPercent, decimal gatewayPercent, decimal gatewayFixed)
    {
        if (mealsTotal < 0)
            throw new ArgumentOutOfRangeException(nameof(mealsTotal));
        if (gatewayPercent < 0 || gatewayPercent >= 100)
            throw new ArgumentOutOfRangeException(nameof(gatewayPercent));

        var deliveryShare = Math.Round(mealsTotal * deliveryPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var platformShare = Math.Round(mealsTotal * platformPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var subtotal = mealsTotal + deliveryShare + platformShare;

        var total = Math.Ceiling((subtotal + gatewayFixed) * 100m / (1m - gatewayPercent / 100m)) / 100m;
        return new PriceBreakdown(mealsTotal, deliveryShare, platformShare, total - subtotal, total);
    }

    public static decimal MealsTotal(IEnumerable<(decimal UnitPrice, int Quantity)> items) =>
        items.Sum(i => i.UnitPrice * i.Quantity);
}
