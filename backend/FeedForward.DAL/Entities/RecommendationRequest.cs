namespace FeedForward.DAL.Entities;

/// <summary>A donor's recommendation request. Table: RecommendationRequests.</summary>
public class RecommendationRequest
{
    public int Id { get; set; }
    public int DonorId { get; set; }
    public int? AreaId { get; set; }
    public int? ModelVersionId { get; set; }
    public decimal Budget { get; set; }
    public int MealsCount { get; set; }
    public bool IsFallback { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public User Donor { get; set; } = null!;
    public Area? Area { get; set; }
    public ModelVersion? ModelVersion { get; set; }
    public ICollection<RecommendationEvent> Events { get; set; } = new List<RecommendationEvent>();
}
