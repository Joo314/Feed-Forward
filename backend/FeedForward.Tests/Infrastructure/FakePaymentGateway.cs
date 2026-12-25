using FeedForward.DAL.External.Payments;

namespace FeedForward.Tests.Infrastructure;

// Test double of Paymob: checkouts get "gw-<n>"; a webhook body is a key the test queued; "valid" is the only good HMAC.
public class FakePaymentGateway : IPaymentGateway
{
    public const string ValidHmac = "valid";

    private readonly Dictionary<string, GatewayTransaction> _webhooks = new();
    private int _counter;

    public bool IsConfigured { get; set; } = true;
    public bool FailRefunds { get; set; }
    // Paymob answers and refuses the refund (counted), unlike FailRefunds (no answer, not counted).
    public bool RefuseRefunds { get; set; }
    public List<GatewayCheckoutRequest> Checkouts { get; } = new();
    public List<(string TransactionId, decimal Amount)> Refunds { get; } = new();

    public Task<GatewayCheckout> CreateCheckoutAsync(GatewayCheckoutRequest request, CancellationToken cancellationToken = default)
    {
        Checkouts.Add(request);
        var id = $"gw-{Interlocked.Increment(ref _counter)}-{Guid.NewGuid():N}";
        return Task.FromResult(new GatewayCheckout(id, $"https://pay.test/{id}"));
    }

    public GatewayTransaction? ReadWebhook(string body, string? hmac) =>
        hmac == ValidHmac && _webhooks.TryGetValue(body, out var transaction) ? transaction : null;

    public Task<GatewayRefundResult> RefundAsync(string transactionId, decimal amount, CancellationToken cancellationToken = default)
    {
        if (FailRefunds)
            throw new HttpRequestException("gateway down");
        if (RefuseRefunds)
            return Task.FromResult(new GatewayRefundResult(false, null, Refused: true));
        Refunds.Add((transactionId, amount));
        return Task.FromResult(new GatewayRefundResult(true, $"rf-{transactionId}"));
    }

    // Queues a webhook for the last checkout and returns the body to send.
    public string QueueWebhook(string gatewayOrderId, decimal amount, bool success = true, string? transactionId = null)
    {
        var body = Guid.NewGuid().ToString("N");
        _webhooks[body] = new GatewayTransaction(transactionId ?? $"tx-{body[..8]}", gatewayOrderId, null,
            (long)(amount * 100m), success, false, false);
        return body;
    }
}
