namespace FeedForward.DAL.Entities;

/// <summary>Meals inside an order. Table: OrderItems.</summary>
public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int MealId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    // Navigation properties
    public Order Order { get; set; } = null!;
    public Meal Meal { get; set; } = null!;
}
