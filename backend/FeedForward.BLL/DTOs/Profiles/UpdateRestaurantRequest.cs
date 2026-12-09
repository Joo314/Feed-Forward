namespace FeedForward.BLL.DTOs.Profiles;

// FR-04.1: PUT /restaurants/me
public class UpdateRestaurantRequest
{
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
}
