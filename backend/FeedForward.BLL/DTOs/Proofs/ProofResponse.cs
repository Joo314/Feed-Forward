using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Proofs;

public class ProofResponse
{
    public int Id { get; set; }
    public int DeliveryId { get; set; }
    public int OrderId { get; set; }
    public int AttemptNo { get; set; }
    public ProofStatus Status { get; set; }
    public OrderStatus OrderStatus { get; set; }
    public DateTimeOffset TakenAt { get; set; }
    // Status = Retake: what to fix (FACE, NO_HAND, NO_PACKAGE, LOW_QUALITY, ...) and how many attempts are left.
    public List<string> Reasons { get; set; } = new();
    public int AttemptsLeft { get; set; }
}
