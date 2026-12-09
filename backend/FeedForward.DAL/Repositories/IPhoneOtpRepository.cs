using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IPhoneOtpRepository : IGenericRepository<PhoneOtp>
{
    Task<PhoneOtp?> GetLatestUnusedAsync(int userId, OtpPurpose purpose);
    Task<List<PhoneOtp>> GetUnusedAsync(int userId, OtpPurpose purpose);
}
