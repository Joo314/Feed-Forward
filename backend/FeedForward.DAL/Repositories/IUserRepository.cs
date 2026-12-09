using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IUserRepository : IGenericRepository<User>
{
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByPhoneAsync(string phone);
    Task<bool> EmailExistsAsync(string email);
    Task<bool> PhoneExistsAsync(string phone);
    Task<User?> GetWithProfilesAsync(int userId);
    Task<PageData<User>> GetAccountsPageAsync(UserRole? role, ApprovalStatus? status, string? search, int page, int pageSize);
}
