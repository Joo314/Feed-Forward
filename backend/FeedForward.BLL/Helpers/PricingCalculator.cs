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
        return CalculateWithDeliveryShare(mealsTotal, deliveryShare, platformPercent, gatewayPercent, gatewayFixed);
    }

    // Same as Calculate, with the delivery share given as an amount (delivery by distance: points × point value).
    public static PriceBreakdown CalculateWithDeliveryShare(decimal mealsTotal, decimal deliveryShare, decimal platformPercent, decimal gatewayPercent, decimal gatewayFixed)
    {
        if (mealsTotal < 0)
            throw new ArgumentOutOfRangeException(nameof(mealsTotal));
        if (deliveryShare < 0)
            throw new ArgumentOutOfRangeException(nameof(deliveryShare));
        if (gatewayPercent < 0 || gatewayPercent >= 100)
            throw new ArgumentOutOfRangeException(nameof(gatewayPercent));

        var platformShare = Math.Round(mealsTotal * platformPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var subtotal = mealsTotal + deliveryShare + platformShare;

        var total = Math.Ceiling((subtotal + gatewayFixed) * 100m / (1m - gatewayPercent / 100m)) / 100m;
        return new PriceBreakdown(mealsTotal, deliveryShare, platformShare, total - subtotal, total);
    }

    // BR-02b: one payment for a multi-restaurant donation. The gateway fee is charged once on the sum of the subtotals and split
    // in proportion to them; the rounding difference goes to the largest child (lowest restaurant id on a tie).
    public static PlanPrice CalculatePlan(IEnumerable<PlanPart> parts, decimal platformPercent, decimal gatewayPercent, decimal gatewayFixed)
    {
        // Gateway-free prices first: they give each child's shares and subtotal.
        var children = parts.OrderBy(p => p.RestaurantId)
            .Select(p => (p.RestaurantId, Price: CalculateWithDeliveryShare(p.MealsTotal, p.DeliveryShare, platformPercent, 0m, 0m)))
            .ToList();
        if (children.Count == 0 || children.Any(c => c.Price.Subtotal <= 0))
            throw new ArgumentException("Every child order needs a positive subtotal.", nameof(parts));

        var subtotal = children.Sum(c => c.Price.Subtotal);
        // The same gross-up as one order, applied to the whole payment.
        var fee = CalculateWithDeliveryShare(subtotal, 0m, 0m, gatewayPercent, gatewayFixed).GatewayFee;
        var shares = children.Select(c => Math.Round(fee * c.Price.Subtotal / subtotal, 2, MidpointRounding.AwayFromZero)).ToList();
        var largest = Enumerable.Range(0, children.Count).MaxBy(i => children[i].Price.Subtotal);
        shares[largest] += fee - shares.Sum();

        var priced = children.Select((c, i) => (c.RestaurantId,
            Price: c.Price with { GatewayFee = shares[i], TotalAmount = c.Price.Subtotal + shares[i] })).ToDictionary(c => c.RestaurantId, c => c.Price);
        return new PlanPrice(priced, subtotal, fee, subtotal + fee);
    }

    // BR-16: a donation of A to a restaurant. MealsAmount is the remainder (the caller rejects <= 0).
    public static DonationSplit SplitDonation(decimal amount, decimal deliveryPercent, decimal platformPercent, decimal gatewayPercent, decimal gatewayFixed)
    {
        var delivery = Math.Round(amount * deliveryPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var platform = Math.Round(amount * platformPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var gateway = Math.Round(amount * gatewayPercent / 100m + gatewayFixed, 2, MidpointRounding.AwayFromZero);
        return new DonationSplit(amount, delivery, platform, gateway, amount - delivery - platform - gateway);
    }

    public static decimal MealsTotal(IEnumerable<(decimal UnitPrice, int Quantity)> items) =>
        items.Sum(i => i.UnitPrice * i.Quantity);
}
