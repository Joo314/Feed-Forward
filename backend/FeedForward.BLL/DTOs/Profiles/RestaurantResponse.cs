using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Profiles;

public class RestaurantResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public string Phone { get; set; } = string.Empty;
    public ApprovalStatus ApprovalStatus { get; set; }
    public string? ReviewNote { get; set; }
}
