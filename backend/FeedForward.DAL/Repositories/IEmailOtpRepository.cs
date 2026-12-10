using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IEmailOtpRepository : IGenericRepository<EmailOtp>
{
    Task<EmailOtp?> GetLatestUnusedAsync(int userId, OtpPurpose purpose);
    Task<List<EmailOtp>> GetUnusedAsync(int userId, OtpPurpose purpose);
}
