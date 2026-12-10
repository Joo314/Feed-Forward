using FeedForward.API.Auth;
using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FeedForward.API.Controllers;

// FR-01: register, phone OTP, login, refresh, logout, password. Rate limited per IP (429 RATE_LIMITED).
[Route("api/v1/auth")]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public class AuthController : ApiControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService) => _authService = authService;

    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(RegisterUserResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(RegisterUserRequest request)
    {
        var result = await _authService.RegisterAsync(request);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Data) : Failure(result);
    }

    [HttpPost("resend-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendOtp(ResendOtpRequest request) =>
        NoContentOrFailure(await _authService.ResendOtpAsync(request));

    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request) =>
        NoContentOrFailure(await _authService.VerifyEmailAsync(request));

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request) =>
        SignedIn(await _authService.LoginAsync(request));

    // The refresh token is read from the httpOnly cookie only.
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh()
    {
        var result = await _authService.RefreshAsync(RefreshTokenCookie.Read(Request));
        if (!result.Succeeded)
            RefreshTokenCookie.Delete(Response);
        return SignedIn(result);
    }

    // Works with the cookie alone, so an expired access token can still log out.
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await _authService.LogoutAsync(RefreshTokenCookie.Read(Request));
        RefreshTokenCookie.Delete(Response);
        return NoContent();
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request) =>
        NoContentOrFailure(await _authService.ForgotPasswordAsync(request));

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request) =>
        NoContentOrFailure(await _authService.ResetPasswordAsync(request));

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var result = await _authService.ChangePasswordAsync(CurrentUserId, request);
        if (result.Succeeded)
            RefreshTokenCookie.Delete(Response);
        return NoContentOrFailure(result);
    }

    private IActionResult SignedIn(BLL.DTOs.Common.ServiceResult<AuthResult> result)
    {
        if (!result.Succeeded)
            return Failure(result);

        var auth = result.Data!;
        RefreshTokenCookie.Write(Response, auth.RefreshToken, auth.RefreshTokenExpiresAt);
        return Ok(new AuthResponse
        {
            AccessToken = auth.AccessToken.Token,
            ExpiresAt = auth.AccessToken.ExpiresAt,
            User = auth.User
        });
    }
}
