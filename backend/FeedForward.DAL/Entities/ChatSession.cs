using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>One chat conversation of a signed-in donor. Table: ChatSessions.</summary>
public class ChatSession
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset LastMessageAt { get; set; }
    public ChatSessionStatus Status { get; set; }

    // Navigation properties
    public User User { get; set; } = null!;
    public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
}
