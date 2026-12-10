using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Notifications;
using FeedForward.BLL.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-20.1 (in-app): the frontend polls this every 30 seconds.
[Route("api/v1/notifications")]
[Authorize]
public class NotificationsController : ApiControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService) => _notificationService = notificationService;

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<NotificationResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMine([FromQuery] PageRequest request) => Ok(await _notificationService.ListMineAsync(CurrentUserId, request));

    // FR-20.2
    [HttpPut("{notificationId:int}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkRead(int notificationId) =>
        NoContentOrFailure(await _notificationService.MarkReadAsync(CurrentUserId, notificationId));

    [HttpPut("read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllRead()
    {
        await _notificationService.MarkAllReadAsync(CurrentUserId);
        return NoContent();
    }
}
