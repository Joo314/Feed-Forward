namespace FeedForward.DAL.External.Ai;

// DeliveryPercent is 0: every restaurant is sent with its own delivery fee (delivery by distance).
public record AiFees(decimal DeliveryPercent, decimal PlatformPercent, decimal GatewayPercent, decimal GatewayFixed);
