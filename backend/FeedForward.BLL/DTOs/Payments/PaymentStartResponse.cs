namespace FeedForward.BLL.DTOs.Payments;

// POST /orders/{id}/pay: the Paymob payment page. It closes with the stock reservation (BR-05).
public class PaymentStartResponse
{
    public string PaymentUrl { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
}
