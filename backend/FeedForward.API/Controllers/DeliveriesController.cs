using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-16, FR-17.1: the provider's own active delivery.
[Route("api/v1/deliveries")]
[Authorize(Roles = nameof(UserRole.DeliveryProvider))]
public class DeliveriesController : ApiControllerBase
{
    private readonly IDeliveryService _deliveryService;

    public DeliveriesController(IDeliveryService deliveryService) => _deliveryService = deliveryService;

    [HttpPost("{deliveryId:int}/pickup")]
    [ProducesResponseType(typeof(DeliveryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> PickUp(int deliveryId) => OkOrFailure(await _deliveryService.PickUpAsync(CurrentUserId, deliveryId));

    // BR-11: one-time token for the in-app camera.
    [HttpPost("{deliveryId:int}/capture-token")]
    [ProducesResponseType(typeof(CaptureTokenResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> CaptureToken(int deliveryId) =>
        OkOrFailure(await _deliveryService.IssueCaptureTokenAsync(CurrentUserId, deliveryId));

    [HttpPost("{deliveryId:int}/proof")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [ProducesResponseType(typeof(ProofResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UploadProof(int deliveryId, [FromForm] UploadProofRequest request, IFormFile? photo) =>
        OkOrFailure(await _deliveryService.UploadProofAsync(CurrentUserId, deliveryId, request, ToUpload(photo)));
}
