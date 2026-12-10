using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Funds;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Interfaces;

// BR-17 / FR-33. The Add methods only stage entries; the caller saves.
public interface ILedgerService
{
    Task<ServiceResult<LedgerResponse>> GetMineAsync(int userId, ListLedgerRequest request);

    // Paid donation: advance repaid first, then +fund, and +credit (once per donation).
    Task AddDonationAsync(RestaurantDonation donation, DateTimeOffset now);

    // Meal-credit order placed (−credit).
    void TakeCredit(Order order, DateTimeOffset now);

    // Meal-credit order failed before pickup (+credit back, once).
    Task ReturnCreditAsync(Order order, DateTimeOffset now);
}
