using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Restaurant profile of a user with Role = Restaurant. Table: Restaurants.</summary>
public class Restaurant
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; }
    public string? ReviewNote { get; set; }
    public string? PayoutWallet { get; set; }
    public WalletIssuer? PayoutIssuer { get; set; }

    // Navigation properties
    public User User { get; set; } = null!;
    public ICollection<Meal> Meals { get; set; } = new List<Meal>();
}
