using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IHandoverProofRepository : IGenericRepository<HandoverProof>
{
    // Tracked, with the delivery, its provider and its order.
    Task<HandoverProof?> GetWithDeliveryAsync(int proofId);
    Task<PageData<HandoverProof>> GetPageAsync(ProofStatus? status, int page, int pageSize);
    Task<HandoverProof?> GetVisibleForOrderAsync(int orderId);
}
