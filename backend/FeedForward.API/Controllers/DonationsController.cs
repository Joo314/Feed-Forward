using FeedForward.BLL.DTOs.Donations;
using FeedForward.BLL.DTOs.Payments;
using FeedForward.BLL.DTOs.Recommendations;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-29, FR-30: one donation split across restaurants.
[Route("api/v1/donations")]
[Authorize(Roles = nameof(UserRole.Donor))]
public class DonationsController : ApiControllerBase
{
    private readonly IRecommendationService _recommendationService;
    private readonly IDonationService _donationService;
    private readonly IPaymentService _paymentService;

    public DonationsController(IRecommendationService recommendationService, IDonationService donationService, IPaymentService paymentService)
    {
        _recommendationService = recommendationService;
        _donationService = donationService;
        _paymentService = paymentService;
    }

    // A proposal with the full price. Nothing is reserved yet.
    [HttpPost("plan")]
    [ProducesResponseType(typeof(DonationPlanResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Plan(GetRecommendationsRequest request) =>
        OkOrFailure(await _recommendationService.PlanAsync(CurrentUserId, request));

    // 201 with every order reserved; 409 TOTAL_CHANGED carries "newTotal".
    [HttpPost]
    [ProducesResponseType(typeof(DonationResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Place(PlaceDonationRequest request)
    {
        var result = await _donationService.PlaceAsync(CurrentUserId, request);
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { donationId = result.Data!.Id }, result.Data) : Failure(result);
    }

    [HttpGet("{donationId:int}")]
    [ProducesResponseType(typeof(DonationResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(int donationId) => OkOrFailure(await _donationService.GetAsync(CurrentUserId, donationId));

    [HttpPost("{donationId:int}/cancel")]
    [ProducesResponseType(typeof(DonationResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(int donationId) => OkOrFailure(await _donationService.CancelAsync(CurrentUserId, donationId));

    // One Paymob payment page for all the orders.
    [HttpPost("{donationId:int}/payment")]
    [ProducesResponseType(typeof(PaymentStartResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> StartPayment(int donationId) => OkOrFailure(await _paymentService.StartDonationAsync(CurrentUserId, donationId));
}
