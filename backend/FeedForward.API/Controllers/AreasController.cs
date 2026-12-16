using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// Delivery by distance: the active drop-off areas a donor or restaurant can choose when placing an order.
[Route("api/v1/areas")]
[Authorize(Roles = $"{nameof(UserRole.Donor)},{nameof(UserRole.Restaurant)}")]
public class AreasController : ApiControllerBase
{
    private readonly IAdminMonitoringService _monitoringService;

    public AreasController(IAdminMonitoringService monitoringService) => _monitoringService = monitoringService;

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AreaResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListActive([FromQuery] PageRequest request) =>
        Ok(await _monitoringService.ListAreasAsync(new ListAreasRequest { IsActive = true, Page = request.Page, PageSize = request.PageSize }));
}
