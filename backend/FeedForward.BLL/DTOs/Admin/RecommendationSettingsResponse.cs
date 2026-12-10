namespace FeedForward.BLL.DTOs.Admin;

public class RecommendationSettingsResponse : RecommendationSettingsRequest
{
    public int Id { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
}
