using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Reports;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-24: the administrator decides donor reports (Confirmed → refund, Rejected → Delivered).
[Route("api/v1/admin/reports")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminReportsController : ApiControllerBase
{
    private readonly IReportService _reportService;

    public AdminReportsController(IReportService reportService) => _reportService = reportService;

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ReportResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ListReportsRequest request) => Ok(await _reportService.ListAsync(request));

    [HttpPut("{reportId:int}")]
    [ProducesResponseType(typeof(ReportResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Decide(int reportId, DecideReportRequest request) =>
        OkOrFailure(await _reportService.DecideAsync(CurrentUserId, reportId, request));
}
