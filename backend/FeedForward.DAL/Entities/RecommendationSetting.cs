namespace FeedForward.DAL.Entities;

/// <summary>Recommendation parameters; a new row per change (BR-13). Insert only. Table: RecommendationSettings.</summary>
public class RecommendationSetting
{
    public int Id { get; set; }
    public decimal SwingCost { get; set; }
    public decimal SwingArea { get; set; }
    public decimal SwingUrgency { get; set; }
    public decimal SavingsRange { get; set; }
    public decimal AreaRadiusKm { get; set; }
    public int MinLeadMinutes { get; set; }
    public int MinOverlapMinutes { get; set; }
    public int UrgencyHorizonMinutes { get; set; }
    public decimal TieEpsilon { get; set; }
    public int TopK { get; set; }
    public int MaxRestaurantsPerDonation { get; set; }
    public int OptimizerTimeLimitMs { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
    public int? CreatedByAdminId { get; set; }

    // Navigation properties
    public User? CreatedByAdmin { get; set; }
}
