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

    public AdminOrdersController(IAdminMonitoringService monitoringService) => _monitoringService = monitoringService;

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<OrderResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ListAdminOrdersRequest request) => Ok(await _monitoringService.ListOrdersAsync(request));

    [HttpGet("{orderId:int}")]
    [ProducesResponseType(typeof(AdminOrderDetailsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(int orderId) => OkOrFailure(await _monitoringService.GetOrderAsync(orderId));
}
