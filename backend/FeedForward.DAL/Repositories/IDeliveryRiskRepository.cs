using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface IDeliveryRiskRepository : IGenericRepository<DeliveryRiskAssessment>
{
    // Assessments of the current offer round of each order (assessed at or after the order's last status change).
    Task<List<DeliveryRiskAssessment>> GetRoundsAsync(IReadOnlyCollection<int> orderIds);
}
