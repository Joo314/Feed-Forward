namespace FeedForward.BLL.DTOs.Orders;

// A temporary link to a handover photo (FR-13). It stops working at ExpiresAt.
public class ProofImageResponse
{
    public string ImageUrl { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
}
