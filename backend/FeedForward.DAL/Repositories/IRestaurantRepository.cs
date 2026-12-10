using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface IRestaurantRepository : IGenericRepository<Restaurant>
{
    Task<Restaurant?> GetByUserIdAsync(int userId);
    Task<Restaurant?> GetWithUserAsync(int restaurantId);

    // Approved restaurants with an active user, for donors (paged, optional name search).
    Task<PageData<Restaurant>> GetApprovedPageAsync(string? search, int page, int pageSize);
}
