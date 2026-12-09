using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class PhoneOtpRepository : GenericRepository<PhoneOtp>, IPhoneOtpRepository
{
    public PhoneOtpRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<PhoneOtp?> GetLatestUnusedAsync(int userId, OtpPurpose purpose) =>
        await _dbSet.Where(o => o.UserId == userId && o.Purpose == purpose && o.UsedAt == null)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .FirstOrDefaultAsync();

    public async Task<List<PhoneOtp>> GetUnusedAsync(int userId, OtpPurpose purpose) =>
        await _dbSet.Where(o => o.UserId == userId && o.Purpose == purpose && o.UsedAt == null).ToListAsync();
}
