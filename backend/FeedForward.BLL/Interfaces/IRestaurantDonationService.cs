using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Funds;

namespace FeedForward.BLL.Interfaces;

// FR-32 / BR-16: the donor pays; the webhook (PaymentService) adds the ledger entries and the thank-you.
public interface IRestaurantDonationService
{
    Task<ServiceResult<RestaurantDonationResponse>> StartAsync(int donorId, int restaurantId, CreateRestaurantDonationRequest request);
}
