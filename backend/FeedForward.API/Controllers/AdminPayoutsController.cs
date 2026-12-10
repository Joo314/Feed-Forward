using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Payouts;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-22.2 / BR-21: all automatic payouts; a failed one can be retried.
[Route("api/v1/admin/payouts")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminPayoutsController : ApiControllerBase
{
    private readonly IPayoutService _payoutService;

    public AdminPayoutsController(IPayoutService payoutService) => _payoutService = payoutService;

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AdminPayoutResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ListPayoutsRequest request) => Ok(await _payoutService.ListAsync(request));

    [HttpPost("{payoutId:int}/retry")]
    [ProducesResponseType(typeof(AdminPayoutResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Retry(int payoutId) => OkOrFailure(await _payoutService.RetryAsync(payoutId));
}
