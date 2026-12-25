using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-22.1: every order, with its deliveries and photo attempts.
[Route("api/v1/admin/orders")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminOrdersController : ApiControllerBase
{
    private readonly IAdminMonitoringService _monitoringService;
    private readonly IPaymentService _paymentService;

    public AdminOrdersController(IAdminMonitoringService monitoringService, IPaymentService paymentService)
    {
        _monitoringService = monitoringService;
        _paymentService = paymentService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<OrderResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ListAdminOrdersRequest request) => Ok(await _monitoringService.ListOrdersAsync(request));

    // Money of failed orders whose donors chose not to track; the platform uses it for another donation.
    [HttpGet("platform-fund")]
    [ProducesResponseType(typeof(PlatformFundResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> PlatformFund() => Ok(await _monitoringService.GetPlatformFundAsync());

    [HttpGet("{orderId:int}")]
    [ProducesResponseType(typeof(AdminOrderDetailsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(int orderId) => OkOrFailure(await _monitoringService.GetOrderAsync(orderId));

    // BR-08: retry the refund of a failed order after the administrator fixed its cause (same idempotency key).
    [HttpPost("{orderId:int}/refund")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RetryRefund(int orderId) => NoContentOrFailure(await _paymentService.RetryRefundAsync(orderId));
}
