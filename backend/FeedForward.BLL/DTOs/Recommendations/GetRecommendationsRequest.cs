namespace FeedForward.BLL.DTOs.Recommendations;

// POST /recommendations and POST /donations/plan. AreaId (optional) = the preferred drop-off area; it sets the delivery fee.
public class GetRecommendationsRequest
{
    public decimal? Budget { get; set; }
    public int? MealsCount { get; set; }
    public int? AreaId { get; set; }
}
