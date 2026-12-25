using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-22.4: service areas.
[Route("api/v1/admin/areas")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminAreasController : ApiControllerBase
{
    private readonly IAdminMonitoringService _monitoringService;

    public AdminAreasController(IAdminMonitoringService monitoringService) => _monitoringService = monitoringService;

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AreaResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ListAreasRequest request) => Ok(await _monitoringService.ListAreasAsync(request));

    [HttpPost]
    [ProducesResponseType(typeof(AreaResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Add(AreaRequest request)
    {
        var result = await _monitoringService.AddAreaAsync(request);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Data) : Failure(result);
    }

    [HttpPut("{areaId:int}")]
    [ProducesResponseType(typeof(AreaResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int areaId, AreaRequest request) => OkOrFailure(await _monitoringService.UpdateAreaAsync(areaId, request));
}
