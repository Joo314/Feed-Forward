using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.DTOs.Common;

namespace FeedForward.BLL.Interfaces;

// FR-01: register, phone verification, login, tokens, password.
public interface IAuthService
{
    Task<ServiceResult<RegisterUserResponse>> RegisterAsync(RegisterUserRequest request);
    Task<ServiceResult> ResendOtpAsync(ResendOtpRequest request);
    Task<ServiceResult> VerifyEmailAsync(VerifyEmailRequest request);
    Task<ServiceResult<AuthResult>> LoginAsync(LoginRequest request);
    Task<ServiceResult<AuthResult>> RefreshAsync(string? refreshToken);
    Task LogoutAsync(string? refreshToken);
    Task<ServiceResult> ForgotPasswordAsync(ForgotPasswordRequest request);
    Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request);
    Task<ServiceResult> ChangePasswordAsync(int userId, ChangePasswordRequest request);
}
