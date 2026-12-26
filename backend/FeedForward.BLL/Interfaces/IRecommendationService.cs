using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Recommendations;

namespace FeedForward.BLL.Interfaces;

// FR-09, FR-29.
public interface IRecommendationService
{
    Task<ServiceResult<RecommendationsResponse>> RecommendAsync(int donorId, GetRecommendationsRequest request);

    // One donation split across restaurants. It proposes only: nothing is reserved or created.
    Task<ServiceResult<DonationPlanResponse>> PlanAsync(int donorId, GetRecommendationsRequest request);
}
