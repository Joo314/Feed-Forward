namespace FeedForward.BLL.DTOs.Deliveries;

// One-time token the in-app camera sends with the photo (BR-11).
public class CaptureTokenResponse
{
    public string CaptureToken { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
}
