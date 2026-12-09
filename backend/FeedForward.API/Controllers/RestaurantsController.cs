using FeedForward.BLL.DTOs.Profiles;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-04.1: the restaurant's own profile (allowed while Pending too).
[Route("api/v1/restaurants")]
public class RestaurantsController : ApiControllerBase
{
    private readonly IRestaurantService _restaurantService;

    public RestaurantsController(IRestaurantService restaurantService) => _restaurantService = restaurantService;

    [HttpGet("me")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(RestaurantResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine() => OkOrFailure(await _restaurantService.GetMineAsync(CurrentUserId));

    [HttpPut("me")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(RestaurantResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMine(UpdateRestaurantRequest request) =>
        OkOrFailure(await _restaurantService.UpdateMineAsync(CurrentUserId, request));
}
