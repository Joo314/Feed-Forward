using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Mapping;

// The order must be loaded with OrderItems.Meal and Restaurant.
public static class OrderMapping
{
    public static OrderResponse ToResponse(this Order order) => Fill(new OrderResponse(), order);

    public static T Fill<T>(T response, Order order) where T : OrderResponse
    {
        response.Id = order.Id;
        response.DonationId = order.DonationId;
        response.RestaurantId = order.RestaurantId;
        response.RestaurantName = order.Restaurant?.Name ?? string.Empty;
        response.Source = order.Source;
        response.Status = order.Status;
        response.Items = order.OrderItems.Select(i => new OrderItemResponse
        {
            MealId = i.MealId,
            MealName = i.Meal?.Name ?? string.Empty,
            Quantity = i.Quantity,
            UnitPrice = i.UnitPrice
        }).ToList();
        response.Breakdown = order.ToBreakdown();
        response.TrackDelivery = order.TrackDelivery;
        response.KeptByPlatformAt = order.KeptByPlatformAt;
        response.AttemptCount = order.AttemptCount;
        response.CreatedAt = order.CreatedAt;
        response.StatusChangedAt = order.StatusChangedAt;
        response.PaidAt = order.PaidAt;
        response.ReadyAt = order.ReadyAt;
        response.DeliveredAt = order.DeliveredAt;
        response.PickupUntil = order.PickupUntil();
        return response;
    }

    public static PriceBreakdownResponse ToBreakdown(this Order order) => new()
    {
        MealsTotal = order.MealsTotal,
        DeliveryShare = order.DeliveryShare,
        DistanceKm = order.DistanceKm,
        DeliveryPoints = order.DeliveryPoints,
        PlatformShare = order.PlatformShare,
        GatewayFee = order.GatewayFee,
        TotalAmount = order.TotalAmount
    };

    // The order can be picked up until the earliest meal's PickupUntil.
    public static DateTimeOffset PickupUntil(this Order order) =>
        order.OrderItems.Count == 0 ? order.CreatedAt : order.OrderItems.Min(i => i.Meal.PickupUntil);

    public static List<PickupItemResponse> ToPickupItems(this Order order) =>
        order.OrderItems.Select(i => new PickupItemResponse { MealName = i.Meal?.Name ?? string.Empty, Quantity = i.Quantity }).ToList();

    public static OfferedOrderResponse ToOfferedResponse(this Order order) => new()
    {
        OrderId = order.Id,
        Status = order.Status,
        RestaurantName = order.Restaurant.Name,
        RestaurantAddress = order.Restaurant.Address,
        Latitude = order.Restaurant.Latitude,
        Longitude = order.Restaurant.Longitude,
        Items = order.ToPickupItems(),
        PickupUntil = order.PickupUntil(),
        DeliveryShare = order.DeliveryShare,
        DeliveryPoints = order.DeliveryPoints,
        DistanceKm = order.DistanceKm,
        OfferedSince = order.StatusChangedAt
    };

    public static DeliveryResponse ToResponse(this Delivery delivery) => new()
    {
        Id = delivery.Id,
        OrderId = delivery.OrderId,
        AttemptNo = delivery.AttemptNo,
        Status = delivery.Status,
        OrderStatus = delivery.Order.Status,
        RestaurantName = delivery.Order.Restaurant.Name,
        RestaurantAddress = delivery.Order.Restaurant.Address,
        Latitude = delivery.Order.Restaurant.Latitude,
        Longitude = delivery.Order.Restaurant.Longitude,
        Items = delivery.Order.ToPickupItems(),
        PickupUntil = delivery.Order.PickupUntil(),
        DeliveryShare = delivery.Order.DeliveryShare,
        AssignedAt = delivery.AssignedAt,
        PickedUpAt = delivery.PickedUpAt,
        DeliveredAt = delivery.DeliveredAt,
        FailureReason = delivery.FailureReason
    };
}
