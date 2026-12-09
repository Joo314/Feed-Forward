using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface IDeliveryProviderRepository : IGenericRepository<DeliveryProvider>
{
    Task<DeliveryProvider?> GetByUserIdAsync(int userId);
}
