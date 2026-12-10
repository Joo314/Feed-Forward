using FeedForward.BLL.DTOs.Payouts;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Deliveries;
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
    private readonly IDeliveryService _deliveryService;
    private readonly IPayoutService _payoutService;

    public ProvidersController(IDeliveryProviderService providerService, IDeliveryService deliveryService, IPayoutService payoutService)
    {
        _providerService = providerService;
        _deliveryService = deliveryService;
        _payoutService = payoutService;
    }

    [HttpGet("me")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(DeliveryProviderResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine() => OkOrFailure(await _providerService.GetMineAsync(CurrentUserId));

    [HttpPut("me")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(DeliveryProviderResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMine(UpdateDeliveryProviderRequest request) =>
        OkOrFailure(await _providerService.UpdateMineAsync(CurrentUserId, request));

    // My deliveries (history and the active one).
    [HttpGet("me/deliveries")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(PagedResult<DeliveryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMyDeliveries([FromQuery] ListDeliveriesRequest request) =>
        OkOrFailure(await _deliveryService.ListMineAsync(CurrentUserId, request));

    // FR-18 / BR-21: what the provider earned (sent and waiting) and every payout.
    [HttpGet("me/earnings")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(EarningsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyEarnings([FromQuery] PageRequest request) =>
        Ok(await _payoutService.GetProviderEarningsAsync(CurrentUserId, request));

    [HttpGet("me/payout-wallet")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(PayoutWalletResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyWallet() => Ok(await _payoutService.GetWalletAsync(CurrentUserId));

    [HttpPut("me/payout-wallet")]
    [Authorize(Roles = nameof(UserRole.DeliveryProvider))]
    [ProducesResponseType(typeof(PayoutWalletResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMyWallet(UpdatePayoutWalletRequest request) =>
        OkOrFailure(await _payoutService.UpdateWalletAsync(CurrentUserId, request));
}
