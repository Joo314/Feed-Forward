namespace FeedForward.BLL.DTOs.Common;

public class HealthResponse
{
    public string Status { get; set; } = string.Empty;
    public string Database { get; set; } = string.Empty;
    public DateTimeOffset CheckedAt { get; set; }
}
