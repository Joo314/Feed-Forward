using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Donations;

namespace FeedForward.BLL.Interfaces;

// FR-30: a donation split across restaurants. Its payment is in IPaymentService.
public interface IDonationService
{
    Task<ServiceResult<DonationResponse>> PlaceAsync(int donorId, PlaceDonationRequest request);
    Task<ServiceResult<DonationResponse>> GetAsync(int donorId, int donationId);
    Task<ServiceResult<DonationResponse>> CancelAsync(int donorId, int donationId);

    // BR-05: the payment time is over. Cancels every order of the donation in one save.
    Task ExpireAsync(int donationId, DateTimeOffset now);
}
