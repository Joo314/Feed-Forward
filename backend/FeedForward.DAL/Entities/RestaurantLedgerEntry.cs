using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Movements of a restaurant's delivery fund, meal credit and advances. Insert only. Table: RestaurantLedgerEntries.</summary>
public class RestaurantLedgerEntry
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public LedgerAccount Account { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public int? RestaurantDonationId { get; set; }
    public int? OrderId { get; set; }
    public int? DeliveryId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public Restaurant Restaurant { get; set; } = null!;
    public RestaurantDonation? RestaurantDonation { get; set; }
    public Order? Order { get; set; }
    public Delivery? Delivery { get; set; }
}
