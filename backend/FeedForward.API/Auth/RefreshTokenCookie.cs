namespace FeedForward.API.Auth;

// The refresh token lives only in an httpOnly; Secure; SameSite=Strict cookie on /api/v1/auth (AGENTS: API rules).
public static class RefreshTokenCookie
{
    public const string Name = "ff_refresh";
    public const string Path = "/api/v1/auth";

    public static void Write(HttpResponse response, string token, DateTimeOffset expiresAt) =>
        response.Cookies.Append(Name, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = Path,
            Expires = expiresAt
        });

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Delete(HttpResponse response) =>
        response.Cookies.Delete(Name, new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = Path });
}
