using FeedForward.BLL.DTOs.Recommendations;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

[Route("api/v1/donations")]
[Authorize(Roles = nameof(UserRole.Donor))]
public class DonationsController : ApiControllerBase
{
    private readonly IRecommendationService _recommendationService;

    public DonationsController(IRecommendationService recommendationService) => _recommendationService = recommendationService;

    // FR-29: a proposal that splits one donation across restaurants, with the full price. Nothing is reserved yet.
    [HttpPost("plan")]
    [ProducesResponseType(typeof(DonationPlanResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Plan(GetRecommendationsRequest request) =>
        OkOrFailure(await _recommendationService.PlanAsync(CurrentUserId, request));
}
