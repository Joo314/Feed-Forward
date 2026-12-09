using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Predicted safe surplus per restaurant and day; never added to stock. Insert only. Table: Forecasts.</summary>
public class Forecast
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public int? ModelVersionId { get; set; }
    public DateOnly TargetDate { get; set; }
    public ForecastHorizon Horizon { get; set; }
    public int PredictedQty { get; set; }
    public int LowerBound { get; set; }
    public int UpperBound { get; set; }
    public ForecastSource Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public Restaurant Restaurant { get; set; } = null!;
    public ModelVersion? ModelVersion { get; set; }
}
