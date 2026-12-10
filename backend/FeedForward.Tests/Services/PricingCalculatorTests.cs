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
}
