using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface IDeliveryProviderRepository : IGenericRepository<DeliveryProvider>
{
    Task<DeliveryProvider?> GetByUserIdAsync(int userId);

    // Providers that may get offers: approved, active, phone verified (BR-06).
    Task<List<DeliveryProvider>> GetEligibleAsync();

    Task<PageData<DeliveryProvider>> GetFlaggedPageAsync(int page, int pageSize);
    Task<DeliveryProvider?> GetWithUserAsync(int providerId);
}
