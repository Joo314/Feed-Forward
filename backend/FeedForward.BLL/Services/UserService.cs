using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

public class UserService : IUserService
{
    private readonly IUserRepository _userRepository;

    public UserService(IUserRepository userRepository) => _userRepository = userRepository;

    public async Task<ServiceResult<UserResponse>> GetMeAsync(int userId)
    {
        var user = await _userRepository.GetWithProfilesAsync(userId);
        return user == null
            ? ServiceResult<UserResponse>.NotFound()
            : ServiceResult<UserResponse>.Success(user.ToUserResponse());
    }
}
