namespace FeedForward.DAL.Entities;

/// <summary>Areas a donor may prefer in a recommendation (not a delivery address). Table: Areas.</summary>
public class Area
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public bool IsActive { get; set; } = true;
}
