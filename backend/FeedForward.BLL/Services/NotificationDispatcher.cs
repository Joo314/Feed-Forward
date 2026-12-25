using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Email;
using FeedForward.DAL.External.Push;
using FeedForward.DAL.Repositories;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

// FR-20.1: in-app always (the row itself); push for every notification; email for the key events.
// Failures are logged and never reach the user's request.
public class NotificationDispatcher : INotificationDispatcher
{
    private static readonly HashSet<NotificationType> EmailTypes = new()
    {
        NotificationType.OrderPaid, NotificationType.OrderDelivered, NotificationType.OrderFailed, NotificationType.OrderRefunded,
        NotificationType.DonationThanks, NotificationType.PhotoNeedsReview, NotificationType.AccountApproved,
        NotificationType.AccountRejected, NotificationType.ReportDecided, NotificationType.PayoutSent, NotificationType.PayoutFailed,
        NotificationType.RefundFailed,
        NotificationType.ReportReceived,
        NotificationType.OrderMoneyKept
    };

    private readonly IUserRepository _userRepository;
    private readonly IDeviceTokenRepository _deviceTokenRepository;
    private readonly IEmailSender _emailSender;
    private readonly IPushSender _pushSender;
    private readonly ILogger<NotificationDispatcher> _logger;

    public NotificationDispatcher(
        IUserRepository userRepository,
        IDeviceTokenRepository deviceTokenRepository,
        IEmailSender emailSender,
        IPushSender pushSender,
        ILogger<NotificationDispatcher> logger)
    {
        _userRepository = userRepository;
        _deviceTokenRepository = deviceTokenRepository;
        _emailSender = emailSender;
        _pushSender = pushSender;
        _logger = logger;
    }

    public async Task DispatchAsync(IReadOnlyList<Notification> notifications, CancellationToken cancellationToken)
    {
        foreach (var notification in notifications)
        {
            try
            {
                await SendAsync(notification, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Notification {NotificationId} could not be sent by email / push.", notification.Id);
            }
        }
    }

    private async Task SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        if (_pushSender.IsConfigured)
        {
            var tokens = await _deviceTokenRepository.GetTokensAsync(notification.UserId);
            if (tokens.Count > 0)
            {
                var data = new Dictionary<string, string> { ["type"] = notification.Type.ToString(), ["notificationId"] = notification.Id.ToString() };
                if (notification.OrderId.HasValue)
                    data["orderId"] = notification.OrderId.Value.ToString();

                var stale = await _pushSender.SendAsync(tokens, notification.Title, notification.Message, data, cancellationToken);
                if (stale.Count > 0)
                    await _deviceTokenRepository.DeleteTokensAsync(stale);
            }
        }

        if (EmailTypes.Contains(notification.Type))
        {
            var user = await _userRepository.GetByIdAsync(notification.UserId);
            if (user != null && user.IsEmailVerified)
                await _emailSender.SendAsync(user.Email, user.Name, $"Feed Forward: {notification.Title}", notification.Message, cancellationToken);
        }
    }
}
