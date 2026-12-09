using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Profiles;

namespace FeedForward.BLL.Interfaces;

// FR-04.2: the provider's own profile.
public interface IDeliveryProviderService
{
    Task<ServiceResult<DeliveryProviderResponse>> GetMineAsync(int userId);
    Task<ServiceResult<DeliveryProviderResponse>> UpdateMineAsync(int userId, UpdateDeliveryProviderRequest request);
}
