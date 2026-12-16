using FeedForward.BLL.Helpers;

namespace FeedForward.Tests.Services;

// BR-02: the gateway fee is added so the platform keeps the full subtotal.
public class PricingCalculatorTests
{
    [Theory]
    [InlineData(400, 10, 1, 2.5, 2, 40, 4, 457.44)]
    [InlineData(400, 10, 1, 2.75, 3, 40, 4, 459.65)]
    [InlineData(0, 10, 1, 2.75, 3, 0, 0, 3.09)]
    public void Calculate_MatchesSrsExamples(decimal meals, decimal d, decimal f, decimal p, decimal c,
        decimal delivery, decimal platform, decimal total)
    {
        var price = PricingCalculator.Calculate(meals, d, f, p, c);

        Assert.Equal(delivery, price.DeliveryShare);
        Assert.Equal(platform, price.PlatformShare);
        Assert.Equal(total, price.TotalAmount);
        Assert.Equal(total - (meals + delivery + platform), price.GatewayFee);
    }

    [Fact]
    public void Calculate_RoundsSharesAwayFromZero_AndTotalUp()
    {
        // 12.25 × 10 % = 1.225 → 1.23 ; 12.25 × 1 % = 0.1225 → 0.12
        var price = PricingCalculator.Calculate(12.25m, 10, 1, 2.75m, 3);

        Assert.Equal(1.23m, price.DeliveryShare);
        Assert.Equal(0.12m, price.PlatformShare);
        // What the gateway keeps never eats into the subtotal.
        var kept = price.TotalAmount - Math.Round(price.TotalAmount * 0.0275m, 2, MidpointRounding.AwayFromZero) - 3m;
        Assert.True(kept >= price.MealsTotal + price.DeliveryShare + price.PlatformShare - 0.01m);
    }

    [Fact]
    public void Calculate_WithAPercent_EqualsCalculate_WithThatDeliveryAmount()
    {
        var byPercent = PricingCalculator.Calculate(400m, 10, 1, 2.75m, 3);
        var byAmount = PricingCalculator.CalculateWithDeliveryShare(400m, 40m, 1, 2.75m, 3);

        Assert.Equal(byPercent, byAmount);
    }

    [Fact]
    public void RoadKm_IsTheStraightLineTimesTheRoadFactor()
    {
        // 0.04° of latitude ≈ 4.45 km straight → × 1.3 = 5.78 km.
        Assert.Equal(5.78m, DeliveryPricing.RoadKm(29.96m, 31.25m, 30.00m, 31.25m));
        Assert.Equal(0m, DeliveryPricing.RoadKm(29.96m, 31.25m, 29.96m, 31.25m));
    }

    [Theory]
    [InlineData(null, 20)]    // no area → the minimum
    [InlineData(0.5, 20)]     // 15 + 3 = 18 → raised to 20
    [InlineData(5.78, 44)]    // 15 + ceiling(28.9) = 44
    [InlineData(40.0, 80)]    // 15 + 200 → capped at 80
    public void Points_AreBasePlusPerKm_KeptBetweenMinAndMax(double? km, int expected)
    {
        Assert.Equal(expected, DeliveryPricing.Points(km.HasValue ? (decimal)km.Value : null, 15, 5m, 20, 80));
    }

    [Fact]
    public void Fee_IsPointsTimesPointValue()
    {
        Assert.Equal(44m, DeliveryPricing.Fee(44, 1m));
        Assert.Equal(22m, DeliveryPricing.Fee(44, 0.5m));
    }
}
