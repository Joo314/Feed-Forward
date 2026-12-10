using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    public NotificationRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<PageData<Notification>> GetUserPageAsync(int userId, int page, int pageSize) =>
        await _dbSet.AsNoTracking().Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .ToPageAsync(page, pageSize);

    public async Task<List<int>> GetActiveAdminIdsAsync() =>
        await _dbContext.Set<User>().AsNoTracking().Where(u => u.Role == UserRole.Admin && u.IsActive).Select(u => u.Id).ToListAsync();

    public async Task<Notification?> GetUserNotificationAsync(int userId, int notificationId) =>
        await _dbSet.FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId);

    public async Task<int> MarkAllReadAsync(int userId) =>
        await _dbSet.Where(n => n.UserId == userId && !n.IsRead).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
}
