using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IOrderRepository : IGenericRepository<Order>
{
    // Tracked, with items + meals, restaurant + owner, donor and every delivery with its provider.
    Task<Order?> GetWithDetailsAsync(int orderId);
    Task<Donation?> GetDonationAsync(int donationId);
    void AddDonation(Donation donation);
    Task<PageData<Order>> GetDonorPageAsync(int donorId, OrderStatus? status, int page, int pageSize);
    Task<PageData<Order>> GetRestaurantPageAsync(int restaurantId, OrderStatus? status, int page, int pageSize);
    Task<List<Order>> GetOfferedAsync();

    // BR-13 fairness input: orders per restaurant since a time, without unpaid and cancelled ones.
    Task<Dictionary<int, int>> CountByRestaurantAsync(IReadOnlyCollection<int> restaurantIds, DateTimeOffset since);
    Task<List<int>> GetDueForTimersAsync(DateTimeOffset now, FeeSetting settings);

    // FR-22.1: every order, filtered (admin).
    Task<PageData<Order>> GetAdminPageAsync(OrderStatus? status, int? restaurantId, DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize);

    // FR-22.1: one order with deliveries and every photo attempt (admin).
    Task<Order?> GetAdminDetailsAsync(int orderId);

    // Money of failed orders kept by the platform: paid − gateway fee − what the restaurant or provider still earned.
    Task<(int Orders, decimal Amount)> GetPlatformFundAsync();
}
