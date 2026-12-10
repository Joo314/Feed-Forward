using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class EmailOtpRepository : GenericRepository<EmailOtp>, IEmailOtpRepository
{
    public EmailOtpRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<EmailOtp?> GetLatestUnusedAsync(int userId, OtpPurpose purpose) =>
        await _dbSet.Where(o => o.UserId == userId && o.Purpose == purpose && o.UsedAt == null)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .FirstOrDefaultAsync();

    public async Task<List<EmailOtp>> GetUnusedAsync(int userId, OtpPurpose purpose) =>
        await _dbSet.Where(o => o.UserId == userId && o.Purpose == purpose && o.UsedAt == null).ToListAsync();
}
