namespace FeedForward.DAL.External.Payments;

public record GatewayRefundResult(bool Succeeded, string? RefundRef);
