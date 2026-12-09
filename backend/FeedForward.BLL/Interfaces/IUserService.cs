using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Common;

namespace FeedForward.BLL.Interfaces;

public interface IUserService
{
    Task<ServiceResult<UserResponse>> GetMeAsync(int userId);
}
