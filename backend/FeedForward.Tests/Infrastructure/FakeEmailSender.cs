using System.Text.RegularExpressions;
using FeedForward.DAL.External.Email;

namespace FeedForward.Tests.Infrastructure;

// Test double for IEmailSender: keeps every message per address so a test can read the OTP.
public class FakeEmailSender : IEmailSender
{
    private readonly Dictionary<string, List<string>> _messages = new(StringComparer.OrdinalIgnoreCase);

    public Task SendAsync(string toEmail, string toName, string subject, string textBody, CancellationToken cancellationToken = default)
    {
        if (!_messages.TryGetValue(toEmail, out var list))
            _messages[toEmail] = list = new List<string>();
        list.Add(textBody);
        return Task.CompletedTask;
    }

    public int CountFor(string email) => _messages.TryGetValue(email, out var list) ? list.Count : 0;

    public string LastCodeFor(string email) => Regex.Match(_messages[email].Last(), "[0-9]{6}").Value;
}
