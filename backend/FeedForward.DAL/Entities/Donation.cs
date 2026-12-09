using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Parent of a multi-restaurant donation: one payment, many child orders. Table: Donations.</summary>
public class Donation
{
    public int Id { get; set; }
    public int DonorId { get; set; }
    public int RequestedQty { get; set; }
    public decimal Budget { get; set; }
    public decimal Total { get; set; }
    public decimal GatewayFee { get; set; }
    public DonationStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public User Donor { get; set; } = null!;
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
