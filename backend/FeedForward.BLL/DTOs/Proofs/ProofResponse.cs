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
}
