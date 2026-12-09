using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Money the administrator paid out to a restaurant or a provider. Table: Settlements.</summary>
public class Settlement
{
    public int Id { get; set; }
    public int AdminId { get; set; }
    public PayeeType PayeeType { get; set; }
    public int? RestaurantId { get; set; }
    public int? ProviderId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset PaidAt { get; set; }
    public string? Note { get; set; }

    // Navigation properties
    public User Admin { get; set; } = null!;
    public Restaurant? Restaurant { get; set; }
    public DeliveryProvider? Provider { get; set; }
}
