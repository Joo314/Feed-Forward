using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>One message in a chat session (donor or assistant). Table: ChatMessages.</summary>
public class ChatMessage
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public ChatSender Sender { get; set; }
    public string Text { get; set; } = string.Empty;
    public ChatIntent? Intent { get; set; }
    public ChatFeedback? Feedback { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public ChatSession Session { get; set; } = null!;
}
