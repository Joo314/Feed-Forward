namespace FeedForward.BLL.DTOs.Payments;

// What the webhook did; logged, never shown to anyone.
public enum WebhookOutcome
{
    OrderPaid,
    PaymentFailed,
    DuplicateIgnored,
    LatePaymentRefunded,
    IgnoredNotPayment,
    UnknownPayment,
    AmountMismatch,
    DonationPaid
}
