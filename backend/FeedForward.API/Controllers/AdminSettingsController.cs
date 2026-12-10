using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-21: fees / timeouts and recommendation settings; every save is a new row (BR-04).
[Route("api/v1/admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminSettingsController : ApiControllerBase
{
    private readonly ISettingsService _settingsService;

    public AdminSettingsController(ISettingsService settingsService) => _settingsService = settingsService;

    [HttpGet("settings")]
    [ProducesResponseType(typeof(FeeSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFees() => Ok(await _settingsService.GetFeesAsync());

    [HttpPut("settings")]
    [ProducesResponseType(typeof(FeeSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveFees(FeeSettingsRequest request) => Ok(await _settingsService.SaveFeesAsync(CurrentUserId, request));

    [HttpGet("recommendation-settings")]
    [ProducesResponseType(typeof(RecommendationSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecommendation() => Ok(await _settingsService.GetRecommendationAsync());

    [HttpPut("recommendation-settings")]
    [ProducesResponseType(typeof(RecommendationSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveRecommendation(RecommendationSettingsRequest request) =>
        Ok(await _settingsService.SaveRecommendationAsync(CurrentUserId, request));
}
