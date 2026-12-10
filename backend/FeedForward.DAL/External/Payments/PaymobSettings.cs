namespace FeedForward.DAL.External.Payments;

// Paymob (Egypt, test mode in development). Keys only in User Secrets: Paymob:SecretKey, Paymob:PublicKey,
// Paymob:HmacSecret, Paymob:CardIntegrationId. NotificationUrl = the public tunnel URL of the webhook.
public class PaymobSettings
{
    public string BaseUrl { get; set; } = "https://accept.paymob.com";
    public string SecretKey { get; set; } = string.Empty;
    public string PublicKey { get; set; } = string.Empty;
    public string HmacSecret { get; set; } = string.Empty;
    public int CardIntegrationId { get; set; }
    public string NotificationUrl { get; set; } = string.Empty;
    public string RedirectionUrl { get; set; } = string.Empty;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(SecretKey) && !string.IsNullOrWhiteSpace(PublicKey) &&
        !string.IsNullOrWhiteSpace(HmacSecret) && CardIntegrationId > 0;
}
