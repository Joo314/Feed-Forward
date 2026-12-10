namespace FeedForward.BLL.DTOs.Payouts;

// The admin also sees the attempts and the last short error code (FR-22.2).
public class AdminPayoutResponse : PayoutResponse
{
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public string? GatewayRef { get; set; }
}
