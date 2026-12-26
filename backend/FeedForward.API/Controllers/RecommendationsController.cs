using FeedForward.BLL.DTOs.Recommendations;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

[Route("api/v1/recommendations")]
[Authorize(Roles = nameof(UserRole.Donor))]
public class RecommendationsController : ApiControllerBase
{
    private readonly IRecommendationService _recommendationService;

    public RecommendationsController(IRecommendationService recommendationService) => _recommendationService = recommendationService;

    // FR-09.1: ranked single-restaurant offers for a budget; POST because every request and its offers are stored (BR-13).
    [HttpPost]
    [ProducesResponseType(typeof(RecommendationsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Recommend(GetRecommendationsRequest request) =>
        OkOrFailure(await _recommendationService.RecommendAsync(CurrentUserId, request));
}
