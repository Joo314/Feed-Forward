namespace FeedForward.DAL.External.Payments;

// Refused = Paymob answered and said no. Not succeeded and not refused = no clear answer (server error): retry later.
// A network error or timeout is thrown as an exception.
public record GatewayRefundResult(bool Succeeded, string? RefundRef, bool Refused = false);
