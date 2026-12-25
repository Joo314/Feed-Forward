using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Profiles;

namespace FeedForward.BLL.Interfaces;

// FR-22.1, FR-22.3, FR-22.4 and the donor's restaurant list.
public interface IAdminMonitoringService
{
    Task<PagedResult<OrderResponse>> ListOrdersAsync(ListAdminOrdersRequest request);
    Task<ServiceResult<AdminOrderDetailsResponse>> GetOrderAsync(int orderId);
    Task<PlatformFundResponse> GetPlatformFundAsync();
    Task<PagedResult<FlaggedProviderResponse>> ListFlaggedProvidersAsync(PageRequest request);
    Task<ServiceResult<FlaggedProviderResponse>> UpdateProviderFlagAsync(int providerId, UpdateProviderFlagRequest request);
    Task<PagedResult<AreaResponse>> ListAreasAsync(ListAreasRequest request);
    Task<ServiceResult<AreaResponse>> AddAreaAsync(AreaRequest request);
    Task<ServiceResult<AreaResponse>> UpdateAreaAsync(int areaId, AreaRequest request);
    Task<PagedResult<RestaurantSummaryResponse>> ListRestaurantsAsync(ListRestaurantsRequest request);
}
