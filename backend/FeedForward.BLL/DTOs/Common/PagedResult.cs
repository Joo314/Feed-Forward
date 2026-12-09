using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.DTOs.Common;

// Paged list returned by the API: { items, page, pageSize, totalCount } (AGENTS: API rules).
public class PagedResult<T>
{
    public static PagedResult<T> From<TSource>(PageData<TSource> data, int pageSize, Func<TSource, T> map) =>
        new() { Items = data.Items.Select(map).ToList(), TotalCount = data.TotalCount, Page = data.Page, PageSize = pageSize };

    public List<T> Items { get; set; } = new();
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
}
