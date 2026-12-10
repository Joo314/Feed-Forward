using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Proofs;

// PUT /admin/proofs/{id}/review: ApprovedByAdmin (photo becomes visible) or RejectedByAdmin (order Failed → refund).
public class ReviewProofRequest
{
    public ProofStatus? Status { get; set; }
}
