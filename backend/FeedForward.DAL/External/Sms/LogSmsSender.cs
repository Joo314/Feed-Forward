using Microsoft.Extensions.Logging;

namespace FeedForward.DAL.External.Sms;

// Dev sender: the SMS (with the OTP) is written to the application log instead of being sent.
public class LogSmsSender : ISmsSender
{
    private readonly ILogger<LogSmsSender> _logger;

    public LogSmsSender(ILogger<LogSmsSender> logger) => _logger = logger;

    public Task SendAsync(string phone, string message)
    {
        _logger.LogInformation("SMS to {Phone}: {Message}", phone, message);
        return Task.CompletedTask;
    }
}
