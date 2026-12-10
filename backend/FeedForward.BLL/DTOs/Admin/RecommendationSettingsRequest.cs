namespace FeedForward.BLL.DTOs.Admin;

// PUT /admin/recommendation-settings (FR-21.2): a new RecommendationSettings row; ranges as the AI service accepts them.
public class RecommendationSettingsRequest
{
    public decimal? SwingCost { get; set; }
    public decimal? SwingArea { get; set; }
    public decimal? SwingUrgency { get; set; }
    public decimal? SavingsRange { get; set; }
    public decimal? AreaRadiusKm { get; set; }
    public int? MinLeadMinutes { get; set; }
    public int? MinOverlapMinutes { get; set; }
    public int? UrgencyHorizonMinutes { get; set; }
    public decimal? TieEpsilon { get; set; }
    public int? TopK { get; set; }
    public int? MaxRestaurantsPerDonation { get; set; }
    public int? OptimizerTimeLimitMs { get; set; }
}
