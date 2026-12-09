namespace FeedForward.BLL.DTOs.Common;

// Query string paging: page (1-based), pageSize (default 20, max 50).
public class PageRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
