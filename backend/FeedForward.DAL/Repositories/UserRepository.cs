using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class UserRepository : GenericRepository<User>, IUserRepository
{
    public UserRepository(AppDbContext dbContext) : base(dbContext) { }

    // Emails are stored lower-case, so the caller passes a lower-case email.
    public async Task<User?> GetByEmailAsync(string email) =>
        await _dbSet.FirstOrDefaultAsync(u => u.Email == email);

    public async Task<User?> GetByPhoneAsync(string phone) =>
        await _dbSet.FirstOrDefaultAsync(u => u.Phone == phone);

    public async Task<bool> EmailExistsAsync(string email) =>
        await _dbSet.AnyAsync(u => u.Email == email);

    public async Task<bool> PhoneExistsAsync(string phone) =>
        await _dbSet.AnyAsync(u => u.Phone == phone);

    public async Task<User?> GetWithProfilesAsync(int userId) =>
        await _dbSet
            .Include(u => u.Restaurant)
            .Include(u => u.DeliveryProvider)
            .FirstOrDefaultAsync(u => u.Id == userId);

    // Admin account list (FR-02): newest first; the approval status filter applies to restaurants and providers only.
    public async Task<PageData<User>> GetAccountsPageAsync(UserRole? role, ApprovalStatus? status, string? search, int page, int pageSize)
    {
        var query = _dbSet.AsNoTracking()
            .Include(u => u.Restaurant)
            .Include(u => u.DeliveryProvider)
            .AsQueryable();

        if (role.HasValue)
            query = query.Where(u => u.Role == role.Value);

        if (status.HasValue)
            query = query.Where(u =>
                (u.Restaurant != null && u.Restaurant.ApprovalStatus == status.Value) ||
                (u.DeliveryProvider != null && u.DeliveryProvider.ApprovalStatus == status.Value));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.Name.Contains(term) || u.Email.Contains(term) || u.Phone.Contains(term)
                                     || (u.Restaurant != null && u.Restaurant.Name.Contains(term)));
        }

        return await query.OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id).ToPageAsync(page, pageSize);
    }
}
