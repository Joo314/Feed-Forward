namespace FeedForward.DAL.Repositories;

// A provider's delivery history up to a decision time (inputs of the delivery-risk rules, BR-19).
public record ProviderDeliveryStats(int Active, int Completed, int Failed, int Expired);
