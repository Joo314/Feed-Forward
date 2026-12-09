using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Profiles;

namespace FeedForward.BLL.Interfaces;

// FR-04.1: the restaurant's own profile.
public interface IRestaurantService
{
    Task<ServiceResult<RestaurantResponse>> GetMineAsync(int userId);
    Task<ServiceResult<RestaurantResponse>> UpdateMineAsync(int userId, UpdateRestaurantRequest request);
}
