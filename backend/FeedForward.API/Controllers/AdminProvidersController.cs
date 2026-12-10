using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-22.3: flagged providers (late deliveries, confirmed reports).
[Route("api/v1/admin/providers")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminProvidersController : ApiControllerBase
{
    private readonly IAdminMonitoringService _monitoringService;

    public AdminProvidersController(IAdminMonitoringService monitoringService) => _monitoringService = monitoringService;

    [HttpGet("flagged")]
    [ProducesResponseType(typeof(PagedResult<FlaggedProviderResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListFlagged([FromQuery] PageRequest request) => Ok(await _monitoringService.ListFlaggedProvidersAsync(request));

    [HttpPut("{providerId:int}/flag")]
    [ProducesResponseType(typeof(FlaggedProviderResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateFlag(int providerId, UpdateProviderFlagRequest request) =>
        OkOrFailure(await _monitoringService.UpdateProviderFlagAsync(providerId, request));
}
