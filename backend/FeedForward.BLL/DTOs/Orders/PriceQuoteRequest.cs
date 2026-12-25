namespace FeedForward.BLL.DTOs.Orders;

// GET /orders/price-quote. Quantity alone prices that many meals. With Amount, the fees come out of the amount
// and Quantity (optional) is the most meals wanted.
public class PriceQuoteRequest
{
    public int MealId { get; set; }
    public int? AreaId { get; set; }
    public int? Quantity { get; set; }
    public decimal? Amount { get; set; }
}
