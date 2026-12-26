namespace FeedForward.BLL.Helpers;

// One child order of a multi-restaurant donation, before pricing.
public record PlanPart(int RestaurantId, decimal MealsTotal, decimal DeliveryShare);
