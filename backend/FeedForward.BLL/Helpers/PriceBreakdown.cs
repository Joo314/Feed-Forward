namespace FeedForward.BLL.Helpers;

// Result of BR-02 for one order.
public record PriceBreakdown(decimal MealsTotal, decimal DeliveryShare, decimal PlatformShare, decimal GatewayFee, decimal TotalAmount)
{
    public decimal Subtotal => MealsTotal + DeliveryShare + PlatformShare;
}
