using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Ai;

namespace FeedForward.BLL.Interfaces;

// BR-14: the only place a photo attempt changes the order status.
public interface IProofReviewService
{
    // What the AI photo check means for an attempt: Accepted, Retake (another attempt is left) or NeedsReview.
    // No answer (null) → NeedsReview (BR-19).
    ProofStatus StatusFor(AiProofResult? check, int attemptNo);

    // Applies the decision (staged, not saved) and stores the check. Accepted / NeedsReview → order Delivered (T12);
    // Retake → the order stays PickedUp and the provider takes a new photo.
    Task DecideAsync(HandoverProof proof, Delivery delivery, AiProofResult? check, DateTimeOffset now);

    Task<PagedResult<AdminProofResponse>> ListAsync(ListProofsRequest request);
    Task<ServiceResult<AdminProofResponse>> GetForAdminAsync(int proofId);

    // FR-27.2: ApprovedByAdmin → visible; RejectedByAdmin → order Failed (T18) and refunded (BR-08).
    Task<ServiceResult<AdminProofResponse>> ReviewAsync(int adminId, int proofId, ReviewProofRequest request);

    // Appeal: the admin reverses a rejected photo.
    Task<ServiceResult<AdminProofResponse>> OverturnRejectionAsync(int adminId, int proofId);

    // FR-13: temporary link to the visible photo (Accepted / ApprovedByAdmin), for the donor of the order or an admin.
    Task<ServiceResult<ProofImageResponse>> GetVisibleImageAsync(int userId, UserRole role, int orderId);
}
