namespace FeedForward.DAL.External.Ai;

public record AiRecommendationRestaurant(int RestaurantId, decimal Latitude, decimal Longitude, int RecentOrders7d, decimal DeliveryFee);
