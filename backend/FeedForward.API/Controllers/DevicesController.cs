using FeedForward.BLL.DTOs.Devices;
using FeedForward.BLL.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-20.3: FCM registration tokens for push notifications.
[Route("api/v1/devices")]
[Authorize]
public class DevicesController : ApiControllerBase
{
    private readonly INotificationService _notificationService;

    public DevicesController(INotificationService notificationService) => _notificationService = notificationService;

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Register(RegisterDeviceRequest request)
    {
        await _notificationService.RegisterDeviceAsync(CurrentUserId, request);
        return NoContent();
    }

    [HttpDelete("{token}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(string token) => NoContentOrFailure(await _notificationService.RemoveDeviceAsync(CurrentUserId, token));
}
