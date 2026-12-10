namespace FeedForward.DAL.External.Payments;

// A verified webhook transaction (HMAC already checked).
public record GatewayTransaction(
    string TransactionId,
    string GatewayOrderId,
    string? MerchantReference,
    long AmountCents,
    bool Success,
    bool Pending,
    bool IsRefundOrVoid);
