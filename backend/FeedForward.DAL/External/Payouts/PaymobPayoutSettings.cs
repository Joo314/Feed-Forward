namespace FeedForward.DAL.External.Payouts;

// Paymob Payouts (Paymob Send). Credentials come from Paymob by email after they enable the service;
// set them only in User Secrets: PaymobPayouts:BaseUrl, ClientId, ClientSecret, Username, Password.
// Not configured → payouts stay Pending (no fake success).
public class PaymobPayoutSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret) &&
        !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
}
