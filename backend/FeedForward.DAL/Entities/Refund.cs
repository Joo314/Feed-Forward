using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Full or partial refund of a payment for one failed order. Table: Refunds.</summary>
public class Refund
{
    public int Id { get; set; }
    public int PaymentId { get; set; }
    public int OrderId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public RefundStatus Status { get; set; }
    public string? RefundRef { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    // Attempts Paymob answered with a refusal (a network error or timeout is not counted).
    public int Attempts { get; set; }
    // The timer does not try again before this time (set after a network error or timeout).
    public DateTimeOffset? NextAttemptAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public Payment Payment { get; set; } = null!;
    public Order Order { get; set; } = null!;
}
