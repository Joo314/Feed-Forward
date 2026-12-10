using System.Security.Cryptography;
using System.Text;
using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;
using Microsoft.AspNetCore.Identity;

namespace FeedForward.BLL.Services;

// FR-01: accounts and tokens. Passwords: PasswordHasher<User>; refresh tokens and OTPs stored hashed (AGENTS: Security).
public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IOtpService _otpService;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IAccessTokenFactory _accessTokenFactory;
    private readonly AdminRegistrationSettings _adminSettings;
    private readonly AuthSettings _authSettings;

    public AuthService(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IOtpService otpService,
        IPasswordHasher<User> passwordHasher,
        IAccessTokenFactory accessTokenFactory,
        AdminRegistrationSettings adminSettings,
        AuthSettings authSettings)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _otpService = otpService;
        _passwordHasher = passwordHasher;
        _accessTokenFactory = accessTokenFactory;
        _adminSettings = adminSettings;
        _authSettings = authSettings;
    }

    // FR-01.1: one role per account; Restaurant / DeliveryProvider get a Pending profile (FR-02.1);
    // Admin only with the secret registration code. The email OTP is sent right after.
    public async Task<ServiceResult<RegisterUserResponse>> RegisterAsync(RegisterUserRequest request)
    {
        var role = request.Role!.Value;
        var email = NormalizeEmail(request.Email);
        var phone = request.Phone.Trim();

        if (role == UserRole.Admin && !IsAdminCodeValid(request.AdminCode))
            return ServiceResult<RegisterUserResponse>.Invalid(ErrorCodes.AdminCodeInvalid);

        if (await _userRepository.EmailExistsAsync(email))
            return ServiceResult<RegisterUserResponse>.Conflict(ErrorCodes.EmailTaken);

        if (await _userRepository.PhoneExistsAsync(phone))
            return ServiceResult<RegisterUserResponse>.Conflict(ErrorCodes.PhoneTaken);

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            Phone = phone,
            Role = role,
            IsEmailVerified = false,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        if (role == UserRole.Restaurant)
        {
            user.Restaurant = new Restaurant
            {
                Name = request.RestaurantName!.Trim(),
                Address = request.Address!.Trim(),
                Latitude = request.Latitude!.Value,
                Longitude = request.Longitude!.Value,
                ApprovalStatus = ApprovalStatus.Pending
            };
        }
        else if (role == UserRole.DeliveryProvider)
        {
            user.DeliveryProvider = new DeliveryProvider
            {
                VehicleType = request.VehicleType!.Value,
                LocationConsent = request.LocationConsent!.Value,
                ApprovalStatus = ApprovalStatus.Pending
            };
        }

        _userRepository.Add(user);
        await _userRepository.SaveChangesAsync();

        // FR-01.2: login stays blocked until the email is verified.
        await _otpService.SendAsync(user, OtpPurpose.VerifyEmail);

        return ServiceResult<RegisterUserResponse>.Success(new RegisterUserResponse
        {
            UserId = user.Id,
            Role = user.Role,
            Email = user.Email,
            IsEmailVerified = user.IsEmailVerified
        });
    }

    // Unknown or already verified emails get the same answer (no account discovery).
    public async Task<ServiceResult> ResendOtpAsync(ResendOtpRequest request)
    {
        var user = await _userRepository.GetByEmailAsync(NormalizeEmail(request.Email));
        if (user == null || user.IsEmailVerified)
            return ServiceResult.Success();

        return await _otpService.SendAsync(user, OtpPurpose.VerifyEmail);
    }

    public async Task<ServiceResult> VerifyEmailAsync(VerifyEmailRequest request)
    {
        var user = await _userRepository.GetByEmailAsync(NormalizeEmail(request.Email));
        if (user == null)
            return ServiceResult.Invalid(ErrorCodes.OtpInvalid);
        if (user.IsEmailVerified)
            return ServiceResult.Conflict(ErrorCodes.EmailAlreadyVerified);

        var check = await _otpService.VerifyAsync(user, OtpPurpose.VerifyEmail, request.Code);
        if (!check.Succeeded)
            return check;

        user.IsEmailVerified = true;
        await _userRepository.SaveChangesAsync();
        return ServiceResult.Success();
    }

    // FR-01.3: email or phone + password. Refused when the email is not verified or the account is inactive;
    // ApprovalStatus is not checked here (a Pending restaurant can log in).
    public async Task<ServiceResult<AuthResult>> LoginAsync(LoginRequest request)
    {
        var login = request.Login.Trim();
        var user = login.Contains('@')
            ? await _userRepository.GetByEmailAsync(NormalizeEmail(login))
            : await _userRepository.GetByPhoneAsync(login);

        if (user == null)
            return ServiceResult<AuthResult>.Unauthorized(ErrorCodes.InvalidCredentials);

        var check = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (check == PasswordVerificationResult.Failed)
            return ServiceResult<AuthResult>.Unauthorized(ErrorCodes.InvalidCredentials);
        if (check == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        if (!user.IsEmailVerified)
            return ServiceResult<AuthResult>.Forbidden(ErrorCodes.EmailNotVerified);
        if (!user.IsActive)
            return ServiceResult<AuthResult>.Forbidden(ErrorCodes.AccountInactive);

        return ServiceResult<AuthResult>.Success(await IssueTokensAsync(user.Id));
    }

    // FR-01.3: refresh tokens are rotated; reuse of a revoked token revokes every token of that user.
    public async Task<ServiceResult<AuthResult>> RefreshAsync(string? refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return ServiceResult<AuthResult>.Unauthorized(ErrorCodes.RefreshTokenInvalid);

        var now = DateTimeOffset.UtcNow;
        var stored = await _refreshTokenRepository.GetByHashAsync(SecretHasher.Hash(refreshToken));
        if (stored == null)
            return ServiceResult<AuthResult>.Unauthorized(ErrorCodes.RefreshTokenInvalid);

        if (stored.RevokedAt != null)
        {
            await RevokeAllAsync(stored.UserId, now);
            await _refreshTokenRepository.SaveChangesAsync();
            return ServiceResult<AuthResult>.Unauthorized(ErrorCodes.RefreshTokenInvalid);
        }

        stored.RevokedAt = now;

        if (stored.ExpiresAt <= now)
        {
            await _refreshTokenRepository.SaveChangesAsync();
            return ServiceResult<AuthResult>.Unauthorized(ErrorCodes.RefreshTokenInvalid);
        }

        if (!stored.User.IsActive)
        {
            await RevokeAllAsync(stored.UserId, now);
            await _refreshTokenRepository.SaveChangesAsync();
            return ServiceResult<AuthResult>.Unauthorized(ErrorCodes.AccountInactive);
        }

        return ServiceResult<AuthResult>.Success(await IssueTokensAsync(stored.UserId));
    }

    public async Task LogoutAsync(string? refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return;

        var stored = await _refreshTokenRepository.GetByHashAsync(SecretHasher.Hash(refreshToken));
        if (stored == null || stored.RevokedAt != null)
            return;

        stored.RevokedAt = DateTimeOffset.UtcNow;
        await _refreshTokenRepository.SaveChangesAsync();
    }

    // FR-01.4: the reset code goes by email. Unknown emails get the same answer.
    public async Task<ServiceResult> ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var user = await _userRepository.GetByEmailAsync(NormalizeEmail(request.Email));
        if (user == null || !user.IsActive)
            return ServiceResult.Success();

        return await _otpService.SendAsync(user, OtpPurpose.ResetPassword);
    }

    public async Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request)
    {
        var user = await _userRepository.GetByEmailAsync(NormalizeEmail(request.Email));
        if (user == null)
            return ServiceResult.Invalid(ErrorCodes.OtpInvalid);

        var check = await _otpService.VerifyAsync(user, OtpPurpose.ResetPassword, request.Code);
        if (!check.Succeeded)
            return check;

        user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
        // The code reached this inbox, so the email is proven too.
        user.IsEmailVerified = true;
        await RevokeAllAsync(user.Id, DateTimeOffset.UtcNow);
        await _userRepository.SaveChangesAsync();
        return ServiceResult.Success();
    }

    // FR-01.5: current + new password; revokes all refresh tokens.
    public async Task<ServiceResult> ChangePasswordAsync(int userId, ChangePasswordRequest request)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
            return ServiceResult.NotFound();

        if (_passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
            return ServiceResult.Invalid(ErrorCodes.CurrentPasswordWrong);

        user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
        await RevokeAllAsync(user.Id, DateTimeOffset.UtcNow);
        await _userRepository.SaveChangesAsync();
        return ServiceResult.Success();
    }

    private async Task<AuthResult> IssueTokensAsync(int userId)
    {
        var user = (await _userRepository.GetWithProfilesAsync(userId))!;
        var now = DateTimeOffset.UtcNow;
        var rawToken = SecretGenerator.NewRefreshToken();
        var expiresAt = now.AddDays(_authSettings.RefreshTokenDays);

        _refreshTokenRepository.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = SecretHasher.Hash(rawToken),
            CreatedAt = now,
            ExpiresAt = expiresAt
        });
        await _refreshTokenRepository.SaveChangesAsync();

        return new AuthResult
        {
            AccessToken = _accessTokenFactory.Create(user),
            RefreshToken = rawToken,
            RefreshTokenExpiresAt = expiresAt,
            User = user.ToUserResponse()
        };
    }

    private async Task RevokeAllAsync(int userId, DateTimeOffset now)
    {
        foreach (var token in await _refreshTokenRepository.GetActiveByUserAsync(userId))
            token.RevokedAt = now;
    }

    private bool IsAdminCodeValid(string? code)
    {
        if (string.IsNullOrEmpty(_adminSettings.Code) || string.IsNullOrEmpty(code))
            return false;

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(code), Encoding.UTF8.GetBytes(_adminSettings.Code));
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
