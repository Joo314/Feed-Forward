using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IOrderRepository : IGenericRepository<Order>
{
    // Tracked, with items + meals, restaurant + owner, donor and every delivery with its provider.
    Task<Order?> GetWithDetailsAsync(int orderId);
    Task<PageData<Order>> GetDonorPageAsync(int donorId, OrderStatus? status, int page, int pageSize);
    Task<PageData<Order>> GetRestaurantPageAsync(int restaurantId, OrderStatus? status, int page, int pageSize);
    Task<List<Order>> GetOfferedAsync();
    Task<List<int>> GetDueForTimersAsync(DateTimeOffset now, FeeSetting settings);
}
