using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

// What the platform owes one payee now (Pending payouts due by now), for the admin's manual settlement.
public class PayeeBalance
{
    public PayeeType PayeeType { get; set; }
    public int? RestaurantId { get; set; }
    public int? ProviderId { get; set; }
    public decimal Amount { get; set; }
    public int Points { get; set; }
    public int Count { get; set; }
}
