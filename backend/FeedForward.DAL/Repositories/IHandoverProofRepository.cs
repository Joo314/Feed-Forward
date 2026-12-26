using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IHandoverProofRepository : IGenericRepository<HandoverProof>
{
    // Tracked, with the delivery, its provider and its order.
    Task<HandoverProof?> GetWithDeliveryAsync(int proofId);
    Task<PageData<HandoverProof>> GetPageAsync(ProofStatus? status, int page, int pageSize);
    Task<HandoverProof?> GetVisibleForOrderAsync(int orderId);

    // FR-27.1: fingerprints a new photo must not repeat: this provider's earlier deliveries and every accepted photo since a
    // time, newest first. The same delivery is left out: a retake looks like the attempt before it.
    Task<List<string>> GetPriorHashesAsync(int providerId, int deliveryId, DateTimeOffset acceptedSince, int max);
}
