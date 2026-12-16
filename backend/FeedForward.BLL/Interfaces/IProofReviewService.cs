using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.Interfaces;

// BR-14: the only place a photo attempt changes the order status.
public interface IProofReviewService
{
    // Decides a new attempt (staged, not saved). Until the AI photo check (cycle 4, F30) the BR-19 fallback applies:
    // the attempt is saved hidden as NeedsReview and the order becomes Delivered (T12).
    Task DecideAsync(HandoverProof proof, Delivery delivery, DateTimeOffset now);

    Task<PagedResult<AdminProofResponse>> ListAsync(ListProofsRequest request);
    Task<ServiceResult<AdminProofResponse>> GetForAdminAsync(int proofId);

    // FR-27.2: ApprovedByAdmin → visible; RejectedByAdmin → order Failed (T18) and refunded (BR-08).
    Task<ServiceResult<AdminProofResponse>> ReviewAsync(int adminId, int proofId, ReviewProofRequest request);

    // Appeal: the admin reverses a rejected photo.
    Task<ServiceResult<AdminProofResponse>> OverturnRejectionAsync(int adminId, int proofId);

    // FR-13: temporary link to the visible photo (Accepted / ApprovedByAdmin), for the donor of the order or an admin.
    Task<ServiceResult<ProofImageResponse>> GetVisibleImageAsync(int userId, UserRole role, int orderId);
}
