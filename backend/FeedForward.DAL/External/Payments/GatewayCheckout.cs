namespace FeedForward.DAL.External.Payments;

// GatewayOrderId = the Paymob order id that comes back in the webhook as obj.order.id.
public record GatewayCheckout(string GatewayOrderId, string PaymentUrl);
