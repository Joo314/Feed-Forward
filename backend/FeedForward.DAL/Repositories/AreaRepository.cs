using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public class AreaRepository : GenericRepository<Area>, IAreaRepository
{
    public AreaRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<PageData<Area>> GetPageAsync(bool? isActive, int page, int pageSize)
    {
        var query = _dbSet.AsQueryable();
        if (isActive.HasValue)
            query = query.Where(a => a.IsActive == isActive.Value);
        return await query.OrderBy(a => a.NameEn).ThenBy(a => a.Id).ToPageAsync(page, pageSize);
    }
}
