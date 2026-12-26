namespace FeedForward.BLL.DTOs.Donations;

// POST /donations (FR-30): the plan the donor confirmed. ExpectedTotal = the total they saw; another total → 409 TOTAL_CHANGED.
public class PlaceDonationRequest
{
    public int? AreaId { get; set; }
    public decimal? Budget { get; set; }
    public decimal? ExpectedTotal { get; set; }
    public bool TrackDelivery { get; set; } = true;
    public List<DonationOrderRequest> Orders { get; set; } = new();
}
