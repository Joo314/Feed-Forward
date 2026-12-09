namespace FeedForward.API.Auth;

public static class RateLimitPolicies
{
    // Auth endpoints: a fixed number of requests per minute per IP ("RateLimiting:AuthPermitPerMinute", default 10).
    public const string Auth = "auth";
}
