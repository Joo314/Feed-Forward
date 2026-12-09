namespace FeedForward.DAL.Entities;

/// <summary>Daily production and sales per restaurant (forecast training data, no category). Table: RestaurantDailyStats.</summary>
public class RestaurantDailyStat
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public DateTimeOffset CutoffAt { get; set; }
    public int? PreparedQty { get; set; }
    public int? SoldQty { get; set; }
    public int? SafeSurplusQty { get; set; }
    public bool IsHoliday { get; set; }
    public bool IsRamadan { get; set; }
    public decimal? TemperatureC { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    // Navigation properties
    public Restaurant Restaurant { get; set; } = null!;
}
