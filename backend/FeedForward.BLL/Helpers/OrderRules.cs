using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.Helpers;

// What placing one order and placing a split donation share: the checks of FR-10.1 and the reservation (BR-03, BR-05).
public static class OrderRules
{
    // Null = the lines can be ordered; otherwise the error code.
    public static string? Check(IReadOnlyCollection<(Meal Meal, int Quantity)> lines, RecommendationSetting settings, DateTimeOffset now)
    {
        if (lines.Any(l => l.Meal.Restaurant.ApprovalStatus != ApprovalStatus.Approved || !l.Meal.Restaurant.User.IsActive))
            return Errors.ErrorCodes.MealNotAvailable;
        if (lines.Any(l => l.Meal.Status is not (MealStatus.Available or MealStatus.SoldOut) || l.Meal.PickupUntil <= now))
            return Errors.ErrorCodes.MealNotAvailable;
        if (lines.Any(l => l.Quantity > l.Meal.QuantityAvailable))
            return Errors.ErrorCodes.OutOfStock;
        if (lines.Any(l => l.Meal.PickupUntil < now.AddMinutes(settings.MinLeadMinutes)))
            return Errors.ErrorCodes.PickupTooSoon;

        var commonStart = lines.Max(l => l.Meal.PickupFrom);
        var commonEnd = lines.Min(l => l.Meal.PickupUntil);
        return (commonEnd - commonStart).TotalMinutes < settings.MinOverlapMinutes ? Errors.ErrorCodes.NoCommonPickupWindow : null;
    }

    // A donor's unpaid order with its fee snapshot; the meals are reserved on the tracked entities, saved by the caller.
    public static Order Reserve(int donorId, IReadOnlyCollection<(Meal Meal, int Quantity)> lines, PriceBreakdown price,
        DTOs.Orders.DeliveryQuoteResponse delivery, FeeSetting fees, bool trackDelivery, DateTimeOffset now)
    {
        var restaurant = lines.First().Meal.Restaurant;
        var order = new Order
        {
            DonorId = donorId,
            RestaurantId = restaurant.Id,
            Restaurant = restaurant,
            Source = OrderSource.DonorPurchase,
            Status = OrderStatus.PendingPayment,
            MealsTotal = price.MealsTotal,
            DeliveryPercent = fees.DeliveryPercent,
            PlatformPercent = fees.PlatformPercent,
            GatewayPercent = fees.GatewayPercent,
            GatewayFixed = fees.GatewayFixed,
            DeliveryShare = price.DeliveryShare,
            DropoffAreaId = delivery.AreaId,
            DistanceKm = delivery.DistanceKm,
            DeliveryPoints = delivery.DeliveryPoints,
            PointValue = delivery.PointValue,
            PlatformShare = price.PlatformShare,
            GatewayFee = price.GatewayFee,
            TotalAmount = price.TotalAmount,
            TrackDelivery = trackDelivery,
            AttemptCount = 0,
            StatusChangedAt = now,
            CreatedAt = now
        };
        foreach (var (meal, quantity) in lines)
        {
            order.OrderItems.Add(new OrderItem { MealId = meal.Id, Meal = meal, Quantity = quantity, UnitPrice = meal.DiscountedPrice });
            meal.QuantityAvailable -= quantity;
            if (meal.QuantityAvailable == 0)
                meal.Status = MealStatus.SoldOut;
        }
        return order;
    }
}
