namespace FeedForward.API.Auth;

// Claim names inside the access token (inbound claim mapping is off, so they are read as written).
public static class AppClaims
{
    public const string UserId = "sub";
    public const string Role = "role";
}
