using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Funds;

public class LedgerEntryResponse
{
    public int Id { get; set; }
    public LedgerAccount Account { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public int? RestaurantDonationId { get; set; }
    public int? OrderId { get; set; }
    public int? DeliveryId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
