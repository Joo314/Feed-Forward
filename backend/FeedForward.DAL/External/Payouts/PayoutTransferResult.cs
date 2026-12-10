namespace FeedForward.DAL.External.Payouts;

public enum PayoutTransferState
{
    Sent,
    Pending,
    Failed
}

// Error is a short code or gateway status for the log / admin, never shown to users.
public record PayoutTransferResult(PayoutTransferState State, string? GatewayRef, string? Error);
