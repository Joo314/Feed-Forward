using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-27.2: the administrator reviews handover photos that need review.
[Route("api/v1/admin/proofs")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class AdminProofsController : ApiControllerBase
{
    private readonly IProofReviewService _proofReviewService;

    public AdminProofsController(IProofReviewService proofReviewService) => _proofReviewService = proofReviewService;

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AdminProofResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ListProofsRequest request) => Ok(await _proofReviewService.ListAsync(request));

    [HttpGet("{proofId:int}")]
    [ProducesResponseType(typeof(AdminProofResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(int proofId) => OkOrFailure(await _proofReviewService.GetForAdminAsync(proofId));

    [HttpPut("{proofId:int}/review")]
    [ProducesResponseType(typeof(AdminProofResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Review(int proofId, ReviewProofRequest request) =>
        OkOrFailure(await _proofReviewService.ReviewAsync(CurrentUserId, proofId, request));

    // Appeal: the provider showed the rejected photo was genuine; its debt is cancelled and it earns the delivery.
    [HttpPost("{proofId:int}/overturn")]
    [ProducesResponseType(typeof(AdminProofResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Overturn(int proofId) =>
        OkOrFailure(await _proofReviewService.OverturnRejectionAsync(CurrentUserId, proofId));
}
