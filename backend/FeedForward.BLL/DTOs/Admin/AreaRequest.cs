namespace FeedForward.BLL.DTOs.Admin;

// POST / PUT /admin/areas (FR-22.4).
public class AreaRequest
{
    public string? NameAr { get; set; }
    public string? NameEn { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsActive { get; set; } = true;
}
