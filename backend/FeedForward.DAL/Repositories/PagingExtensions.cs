using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public static class PagingExtensions
{
    // Count, then Skip/Take on the IQueryable: the paging runs in SQL, only one page is loaded.
    public static async Task<PageData<T>> ToPageAsync<T>(this IQueryable<T> ordered, int page, int pageSize)
    {
        var total = await ordered.CountAsync();
        var totalPages = total == 0 ? 1 : (int)Math.Ceiling((double)total / pageSize);
        var current = Math.Clamp(page, 1, totalPages);

        return new PageData<T>
        {
            TotalCount = total,
            Page = current,
            Items = await ordered.Skip((current - 1) * pageSize).Take(pageSize).ToListAsync()
        };
    }
}
