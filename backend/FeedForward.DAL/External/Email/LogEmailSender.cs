using Microsoft.Extensions.Logging;

namespace FeedForward.DAL.External.Email;

// Used only in Development while Smtp:Username / Smtp:Password are not set: the email is written to the log.
public class LogEmailSender : IEmailSender
{
    private readonly ILogger<LogEmailSender> _logger;

    public LogEmailSender(ILogger<LogEmailSender> logger) => _logger = logger;

    public Task SendAsync(string toEmail, string toName, string subject, string textBody, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("SMTP is not configured. Email to {Email}: {Subject} | {Body}", toEmail, subject, textBody);
        return Task.CompletedTask;
    }
}
