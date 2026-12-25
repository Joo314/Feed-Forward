namespace FeedForward.BLL.DTOs.Orders;

// Quantity = 0: the amount does not cover one meal, and Breakdown is the price of one meal.
public class PriceQuoteResponse
{
    public int Quantity { get; set; }
    public PriceBreakdownResponse Breakdown { get; set; } = new();
    // The part of the amount that is not charged (less than one more meal).
    public decimal Unspent { get; set; }
}
