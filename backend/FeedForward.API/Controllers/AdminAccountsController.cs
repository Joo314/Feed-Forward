using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-02: administrator account review.
[Route("api/v1/admin/accounts")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminAccountsController : ApiControllerBase
{
    private readonly IAccountReviewService _accountReviewService;

    public AdminAccountsController(IAccountReviewService accountReviewService) => _accountReviewService = accountReviewService;

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AccountResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ListAccountsRequest request) =>
        Ok(await _accountReviewService.ListAsync(request));

    [HttpPut("{userId:int}/status")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateStatus(int userId, UpdateAccountStatusRequest request) =>
        OkOrFailure(await _accountReviewService.UpdateStatusAsync(CurrentUserId, userId, request));
}
