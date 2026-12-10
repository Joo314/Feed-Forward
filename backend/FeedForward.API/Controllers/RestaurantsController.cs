using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Funds;
using FeedForward.BLL.DTOs.Payouts;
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
    private readonly IAdminMonitoringService _monitoringService;
    private readonly IRestaurantDonationService _donationService;
    private readonly ILedgerService _ledgerService;
    private readonly IPayoutService _payoutService;

    public RestaurantsController(IRestaurantService restaurantService, IMealService mealService, IOrderService orderService,
        IAdminMonitoringService monitoringService, IRestaurantDonationService donationService, ILedgerService ledgerService, IPayoutService payoutService)
    {
        _restaurantService = restaurantService;
        _mealService = mealService;
        _orderService = orderService;
        _monitoringService = monitoringService;
        _donationService = donationService;
        _ledgerService = ledgerService;
        _payoutService = payoutService;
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

    // FR-34 / BR-18: meals sent from the meal credit or the restaurant's own surplus; starts Paid.
    [HttpPost("me/orders")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> SendMeals(PlaceRestaurantOrderRequest request)
    {
        var result = await _orderService.PlaceForRestaurantAsync(CurrentUserId, request);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Data) : Failure(result);
    }

    // FR-33: delivery fund, meal credit and advances with their entries.
    [HttpGet("me/ledger")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(LedgerResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyLedger([FromQuery] ListLedgerRequest request) =>
        OkOrFailure(await _ledgerService.GetMineAsync(CurrentUserId, request));

    // BR-21: the automatic payouts for the meals the restaurant handed over.
    [HttpGet("me/payouts")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(EarningsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMyPayouts([FromQuery] PageRequest request) =>
        Ok(await _payoutService.GetRestaurantPayoutsAsync(CurrentUserId, request));

    [HttpGet("me/payout-wallet")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(PayoutWalletResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyWallet() => Ok(await _payoutService.GetWalletAsync(CurrentUserId));

    [HttpPut("me/payout-wallet")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(PayoutWalletResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMyWallet(UpdatePayoutWalletRequest request) =>
        OkOrFailure(await _payoutService.UpdateWalletAsync(CurrentUserId, request));

    // Approved restaurants a donor can donate to (FR-32).
    [HttpGet]
    [Authorize(Roles = nameof(UserRole.Donor))]
    [ProducesResponseType(typeof(PagedResult<RestaurantSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ListRestaurantsRequest request) => Ok(await _monitoringService.ListRestaurantsAsync(request));

    // FR-32 / BR-16: returns the split and the Paymob page; the webhook does the rest.
    [HttpPost("{restaurantId:int}/donations")]
    [Authorize(Roles = nameof(UserRole.Donor))]
    [ProducesResponseType(typeof(RestaurantDonationResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Donate(int restaurantId, CreateRestaurantDonationRequest request)
    {
        var result = await _donationService.StartAsync(CurrentUserId, restaurantId, request);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Data) : Failure(result);
    }
}
