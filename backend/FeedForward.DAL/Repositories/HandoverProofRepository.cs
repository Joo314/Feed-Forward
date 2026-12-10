using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class HandoverProofRepository : GenericRepository<HandoverProof>, IHandoverProofRepository
{
    public HandoverProofRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<HandoverProof?> GetWithDeliveryAsync(int proofId) =>
        await _dbSet
            .Include(p => p.Delivery).ThenInclude(d => d.Provider).ThenInclude(p => p.User)
            .Include(p => p.Delivery).ThenInclude(d => d.Order)
            .FirstOrDefaultAsync(p => p.Id == proofId);

    public async Task<PageData<HandoverProof>> GetPageAsync(ProofStatus? status, int page, int pageSize)
    {
        var query = _dbSet.AsNoTracking().Include(p => p.Delivery).ThenInclude(d => d.Provider).ThenInclude(p => p.User).AsQueryable();
        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);

        return await query.OrderBy(p => p.TakenAt).ThenBy(p => p.Id).ToPageAsync(page, pageSize);
    }

    // The photo the donor may see: Accepted or ApprovedByAdmin only (BR-14).
    public async Task<HandoverProof?> GetVisibleForOrderAsync(int orderId) =>
        await _dbSet.AsNoTracking()
            .Where(p => p.Delivery.OrderId == orderId && (p.Status == ProofStatus.Accepted || p.Status == ProofStatus.ApprovedByAdmin))
            .OrderByDescending(p => p.TakenAt)
            .FirstOrDefaultAsync();
}
