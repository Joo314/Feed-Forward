using FeedForward.BLL.DTOs.Profiles;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-04.2: the delivery provider's own profile.
[Route("api/v1/providers")]
public class ProvidersController : ApiControllerBase
{
    private readonly IDeliveryProviderService _providerService;

    public ProvidersController(IDeliveryProviderService providerService) => _providerService = providerService;

    [HttpGet("me")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(DeliveryProviderResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine() => OkOrFailure(await _providerService.GetMineAsync(CurrentUserId));

    [HttpPut("me")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(DeliveryProviderResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMine(UpdateDeliveryProviderRequest request) =>
        OkOrFailure(await _providerService.UpdateMineAsync(CurrentUserId, request));
}
