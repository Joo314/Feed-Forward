namespace FeedForward.BLL.DTOs.Orders;

public class OrderItemResponse
{
    public int MealId { get; set; }
    public string MealName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
