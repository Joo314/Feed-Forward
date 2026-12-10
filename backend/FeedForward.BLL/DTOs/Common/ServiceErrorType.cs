namespace FeedForward.BLL.DTOs.Common;

// Kind of failure; the API turns it into the HTTP status (joo-api-error-standard).
public enum ServiceErrorType
{
    None,
    Validation,         // 400
    Unauthorized,       // 401
    Forbidden,          // 403
    NotFound,           // 404 (also "not yours")
    Conflict,           // 409
    TooManyRequests,    // 429
    ServiceUnavailable  // 503 (a required external service is down or not configured)
}
