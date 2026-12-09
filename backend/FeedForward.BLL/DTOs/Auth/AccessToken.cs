namespace FeedForward.BLL.DTOs.Auth;

// A signed JWT access token (15 min) and its expiry.
public record AccessToken(string Token, DateTimeOffset ExpiresAt);
