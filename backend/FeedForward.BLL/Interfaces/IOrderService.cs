using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.Interfaces;

public interface IOrderService
{
    Task<ServiceResult<OrderResponse>> PlaceAsync(int donorId, PlaceOrderRequest request);
    Task<ServiceResult<OrderResponse>> PlaceForRestaurantAsync(int userId, PlaceRestaurantOrderRequest request);
    Task<ServiceResult<DeliveryQuoteResponse>> QuoteDeliveryAsync(int restaurantId, int areaId);
    Task<ServiceResult<PriceQuoteResponse>> QuotePriceAsync(PriceQuoteRequest request);
    Task<ServiceResult<OrderResponse>> CancelAsync(int donorId, int orderId);
    Task<ServiceResult<OrderDetailsResponse>> GetAsync(int userId, UserRole role, int orderId);
    Task<PagedResult<OrderResponse>> ListMineAsync(int donorId, ListOrdersRequest request);
    Task<ServiceResult<PagedResult<OrderResponse>>> ListRestaurantAsync(int userId, ListOrdersRequest request);
    Task<ServiceResult<OrderResponse>> MarkReadyAsync(int userId, int orderId);

    // The only way an order changes status (SRS §4, T0-T22). Staged on the tracked order, not saved.
    ServiceResult ChangeStatus(Order order, OrderStatus to, DateTimeOffset now);

    // BR-05: gives the reserved meals back (Cancelled). Staged, not saved.
    void ReleaseStock(Order order, DateTimeOffset now);
}
