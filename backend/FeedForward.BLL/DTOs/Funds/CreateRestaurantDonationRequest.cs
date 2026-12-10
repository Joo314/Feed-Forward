namespace FeedForward.BLL.DTOs.Funds;

// POST /restaurants/{id}/donations (FR-32).
public class CreateRestaurantDonationRequest
{
    public decimal? Amount { get; set; }
}
