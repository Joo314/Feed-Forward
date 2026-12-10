using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IDeliveryRepository : IGenericRepository<Delivery>
{
    // Tracked, with the order (items, meals, restaurant, donor) and the provider.
    Task<Delivery?> GetWithOrderAsync(int deliveryId);
    Task<PageData<Delivery>> GetProviderPageAsync(int providerId, DeliveryStatus? status, int page, int pageSize);
    Task<Dictionary<int, ProviderDeliveryStats>> GetStatsAsync(IReadOnlyCollection<int> providerIds, DateTimeOffset upTo);
    Task<int> CountPhotoAttemptsAsync(int deliveryId);
}
