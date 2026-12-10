using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Interfaces;

// BR-06 offer model, with the BR-19 rules for delivery risk until the AI model (cycle 4, F31).
public interface IOfferService
{
    // At T3 (ReadyForPickup) and T5 / T8 (Reassigned): assess every eligible provider and notify the first wave. Staged, not saved.
    Task StartRoundAsync(Order order, DateTimeOffset now);

    Task<List<OfferedOrderResponse>> GetOffersForAsync(int providerId, DateTimeOffset now);

    Task<bool> IsOfferedToAsync(Order order, int providerId, DateTimeOffset now);
}
