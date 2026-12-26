using FeedForward.BLL.DTOs.Orders;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Helpers;

public static class DeliveryQuotes
{
    // Delivery by distance from a restaurant to an area; no area → the minimum points.
    public static DeliveryQuoteResponse For(Restaurant restaurant, Area? area, FeeSetting fees)
    {
        decimal? km = area == null ? null : DeliveryPricing.RoadKm(restaurant.Latitude, restaurant.Longitude, area.Latitude, area.Longitude);
        var points = DeliveryPricing.Points(km, fees.DeliveryBasePoints, fees.DeliveryPointsPerKm, fees.DeliveryMinPoints, fees.DeliveryMaxPoints);
        return new DeliveryQuoteResponse
        {
            RestaurantId = restaurant.Id,
            AreaId = area?.Id,
            DistanceKm = km,
            DeliveryPoints = points,
            PointValue = fees.PointValue,
            DeliveryFee = DeliveryPricing.Fee(points, fees.PointValue)
        };
    }
}
