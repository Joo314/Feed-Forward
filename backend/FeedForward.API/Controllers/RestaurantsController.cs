using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.DTOs.Orders;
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
    private readonly IMealService _mealService;
    private readonly IOrderService _orderService;

    public RestaurantsController(IRestaurantService restaurantService, IMealService mealService, IOrderService orderService)
    {
        _restaurantService = restaurantService;
        _mealService = mealService;
        _orderService = orderService;
    }

    [HttpGet("me")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(RestaurantResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine() => OkOrFailure(await _restaurantService.GetMineAsync(CurrentUserId));

    [HttpPut("me")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(RestaurantResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMine(UpdateRestaurantRequest request) =>
        OkOrFailure(await _restaurantService.UpdateMineAsync(CurrentUserId, request));

    // FR-06: my meals (any status).
    [HttpGet("me/meals")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(PagedResult<MealResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMyMeals([FromQuery] ListMyMealsRequest request) =>
        OkOrFailure(await _mealService.ListMineAsync(CurrentUserId, request));

    // FR-07: incoming orders.
    [HttpGet("me/orders")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(PagedResult<OrderResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMyOrders([FromQuery] ListOrdersRequest request) =>
        OkOrFailure(await _orderService.ListRestaurantAsync(CurrentUserId, request));
}
