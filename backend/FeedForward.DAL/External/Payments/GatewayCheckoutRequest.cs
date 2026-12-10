namespace FeedForward.DAL.External.Payments;

// What the gateway needs to open a payment page. Reference = our Payment.IdempotencyKey (sent as special_reference).
public record GatewayCheckoutRequest(
    decimal Amount,
    string Reference,
    string ItemName,
    string CustomerName,
    string Email,
    string Phone,
    int ExpiresInSeconds);
