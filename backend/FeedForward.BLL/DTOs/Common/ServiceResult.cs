namespace FeedForward.BLL.DTOs.Common;

// Result of a service call (same idea as Taska): Succeeded, or a failure with a stable UPPER_SNAKE code
// from ErrorCodes that the frontend turns into a short Arabic message.
public class ServiceResult
{
    public bool Succeeded { get; protected set; }
    public ServiceErrorType ErrorType { get; protected set; }
    public string? ErrorCode { get; protected set; }

    // Seconds the caller should wait (429 only, sent as Retry-After).
    public int? RetryAfterSeconds { get; protected set; }

    // Extra ProblemDetails members, for example "newBreakdown" on 409 TOTAL_CHANGED (FR-11).
    public IDictionary<string, object?>? Extensions { get; protected set; }

    public static ServiceResult Success() => new() { Succeeded = true };

    public static ServiceResult Failure(ServiceErrorType type, string code, int? retryAfterSeconds = null) =>
        new() { Succeeded = false, ErrorType = type, ErrorCode = code, RetryAfterSeconds = retryAfterSeconds };

    public static ServiceResult Invalid(string code) => Failure(ServiceErrorType.Validation, code);
    public static ServiceResult Unauthorized(string code) => Failure(ServiceErrorType.Unauthorized, code);
    public static ServiceResult Forbidden(string code) => Failure(ServiceErrorType.Forbidden, code);
    public static ServiceResult NotFound(string code = Errors.ErrorCodes.NotFound) => Failure(ServiceErrorType.NotFound, code);
    public static ServiceResult Conflict(string code) => Failure(ServiceErrorType.Conflict, code);
    public static ServiceResult Unavailable(string code = Errors.ErrorCodes.ServiceUnavailable) => Failure(ServiceErrorType.ServiceUnavailable, code);
    public static ServiceResult TooManyRequests(string code, int retryAfterSeconds) =>
        Failure(ServiceErrorType.TooManyRequests, code, retryAfterSeconds);
}
