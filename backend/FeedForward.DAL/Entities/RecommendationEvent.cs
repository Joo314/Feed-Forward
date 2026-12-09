using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Shown / clicked / selected / paid events per candidate (Learning to Rank data). Insert only. Table: RecommendationEvents.</summary>
public class RecommendationEvent
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public int RestaurantId { get; set; }
    public int? OrderId { get; set; }
    public int? ModelVersionId { get; set; }
    public int ShownPosition { get; set; }
    public decimal? Score { get; set; }
    public string FeatureSnapshot { get; set; } = string.Empty;
    public RecommendationEventType EventType { get; set; }
    public DateTimeOffset EventAt { get; set; }

    // Navigation properties
    public RecommendationRequest Request { get; set; } = null!;
    public Restaurant Restaurant { get; set; } = null!;
    public Order? Order { get; set; }
    public ModelVersion? ModelVersion { get; set; }
}
