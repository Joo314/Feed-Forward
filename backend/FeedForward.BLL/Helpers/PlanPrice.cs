namespace FeedForward.BLL.Helpers;

// Result of BR-02b. Children: restaurant id → its price; its GatewayFee is its share of the one fee and its TotalAmount is
// what is refunded when that child order fails.
public record PlanPrice(IReadOnlyDictionary<int, PriceBreakdown> Children, decimal Subtotal, decimal GatewayFee, decimal TotalAmount);
