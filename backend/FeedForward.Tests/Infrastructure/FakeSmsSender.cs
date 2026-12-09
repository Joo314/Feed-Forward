using System.Text.RegularExpressions;
using FeedForward.DAL.External.Sms;

namespace FeedForward.Tests.Infrastructure;

// Test double for ISmsSender: keeps the last message per phone so a test can read the OTP.
public class FakeSmsSender : ISmsSender
{
    private readonly Dictionary<string, List<string>> _messages = new();

    public Task SendAsync(string phone, string message)
    {
        if (!_messages.TryGetValue(phone, out var list))
            _messages[phone] = list = new List<string>();
        list.Add(message);
        return Task.CompletedTask;
    }

    public int CountFor(string phone) => _messages.TryGetValue(phone, out var list) ? list.Count : 0;

    public string LastCodeFor(string phone) => Regex.Match(_messages[phone].Last(), "[0-9]{6}").Value;
}
