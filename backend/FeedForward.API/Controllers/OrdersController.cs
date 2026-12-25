using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Payments;
using FeedForward.BLL.DTOs.Reports;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-07, FR-10 to FR-15.
[Route("api/v1/orders")]
public class OrdersController : ApiControllerBase
{
    private readonly IOrderService _orderService;
    private readonly IPaymentService _paymentService;
    private readonly IDeliveryService _deliveryService;
    private readonly IProofReviewService _proofReviewService;
    private readonly IReportService _reportService;

    public OrdersController(IOrderService orderService, IPaymentService paymentService, IDeliveryService deliveryService, IProofReviewService proofReviewService,
        IReportService reportService)
    {
        _orderService = orderService;
        _paymentService = paymentService;
        _deliveryService = deliveryService;
        _proofReviewService = proofReviewService;
        _reportService = reportService;
    }

    // FR-10.1: 201 with the reserved order; 409 TOTAL_CHANGED carries "newBreakdown".
    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Donor))]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Place(PlaceOrderRequest request)
    {
        var result = await _orderService.PlaceAsync(CurrentUserId, request);
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { orderId = result.Data!.Id }, result.Data) : Failure(result);
    }

    // Delivery by distance: the fee from a restaurant to a drop-off area, shown before the order is placed.
    [HttpGet("delivery-quote")]
    [Authorize(Roles = $"{nameof(UserRole.Donor)},{nameof(UserRole.Restaurant)}")]
    [ProducesResponseType(typeof(DeliveryQuoteResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeliveryQuote([FromQuery] int restaurantId, [FromQuery] int areaId) =>
        OkOrFailure(await _orderService.QuoteDeliveryAsync(restaurantId, areaId));

    // The full price before the order is placed: by number of meals, or the most meals an amount pays for with its fees.
    [HttpGet("price-quote")]
    [Authorize(Roles = nameof(UserRole.Donor))]
    [ProducesResponseType(typeof(PriceQuoteResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> PriceQuote([FromQuery] PriceQuoteRequest request) => OkOrFailure(await _orderService.QuotePriceAsync(request));

    [HttpGet]
    [Authorize(Roles = nameof(UserRole.Donor))]
    [ProducesResponseType(typeof(PagedResult<OrderResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMine([FromQuery] ListOrdersRequest request) => Ok(await _orderService.ListMineAsync(CurrentUserId, request));

    [HttpGet("{orderId:int}")]
    [Authorize(Roles = $"{nameof(UserRole.Donor)},{nameof(UserRole.Restaurant)},{nameof(UserRole.Admin)}")]
    [ProducesResponseType(typeof(OrderDetailsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(int orderId) => OkOrFailure(await _orderService.GetAsync(CurrentUserId, CurrentRole, orderId));

    [HttpPost("{orderId:int}/cancel")]
    [Authorize(Roles = nameof(UserRole.Donor))]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(int orderId) => OkOrFailure(await _orderService.CancelAsync(CurrentUserId, orderId));

    // T10: the restaurant handed the order to the assigned provider; its held money becomes payable.
    [HttpPost("{orderId:int}/handover")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmHandover(int orderId) => OkOrFailure(await _deliveryService.ConfirmHandoverAsync(CurrentUserId, orderId));

    // FR-10.2: returns the Paymob payment page URL.
    [HttpPost("{orderId:int}/payment")]
    [Authorize(Roles = nameof(UserRole.Donor))]
    [ProducesResponseType(typeof(PaymentStartResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> StartPayment(int orderId) => OkOrFailure(await _paymentService.StartAsync(CurrentUserId, orderId));

    // FR-23 / BR-09: the donor reports a delivered order within 24 h of the photo becoming visible.
    [HttpPost("{orderId:int}/report")]
    [Authorize(Roles = nameof(UserRole.Donor))]
    [ProducesResponseType(typeof(ReportResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Report(int orderId, CreateReportRequest request)
    {
        var result = await _reportService.CreateAsync(CurrentUserId, orderId, request);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Data) : Failure(result);
    }

    // FR-13: temporary link to the visible handover photo.
    [HttpGet("{orderId:int}/proof")]
    [Authorize(Roles = $"{nameof(UserRole.Donor)},{nameof(UserRole.Restaurant)},{nameof(UserRole.Admin)}")]
    [ProducesResponseType(typeof(ProofImageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProof(int orderId) =>
        OkOrFailure(await _proofReviewService.GetVisibleImageAsync(CurrentUserId, CurrentRole, orderId));

    // FR-07: the restaurant marks a paid order ready for pickup.
    [HttpPost("{orderId:int}/ready")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkReady(int orderId) => OkOrFailure(await _orderService.MarkReadyAsync(CurrentUserId, orderId));

    // FR-15.1: orders offered to me now.
    [HttpGet("offered")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(List<OfferedOrderResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Offered() => OkOrFailure(await _deliveryService.GetOffersAsync(CurrentUserId));

    // FR-15.2: first accept wins; the other providers get 409 ORDER_ALREADY_TAKEN.
    [HttpPost("{orderId:int}/accept")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(DeliveryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Accept(int orderId, AcceptOrderRequest request) =>
        OkOrFailure(await _deliveryService.AcceptAsync(CurrentUserId, orderId, request));
}
