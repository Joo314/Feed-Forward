namespace FeedForward.DAL.External.Payments;

// Payment gateway (Paymob). Payments are confirmed only by the webhook, verified with HMAC (NFR-03).
public interface IPaymentGateway
{
    bool IsConfigured { get; }

    Task<GatewayCheckout> CreateCheckoutAsync(GatewayCheckoutRequest request, CancellationToken cancellationToken = default);

    // Returns null when the body cannot be read or the HMAC does not match.
    GatewayTransaction? ReadWebhook(string body, string? hmac);

    Task<GatewayRefundResult> RefundAsync(string transactionId, decimal amount, CancellationToken cancellationToken = default);
}
