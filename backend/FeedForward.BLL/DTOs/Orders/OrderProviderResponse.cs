namespace FeedForward.BLL.DTOs.Orders;

// Shown to the donor only once the order is Assigned or later (FR-12). Phone is null for the restaurant view.
public class OrderProviderResponse
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
}
