namespace FeedForward.BLL.Helpers;

public record DonationSplit(decimal Amount, decimal DeliveryAmount, decimal PlatformAmount, decimal GatewayFee, decimal MealsAmount);
