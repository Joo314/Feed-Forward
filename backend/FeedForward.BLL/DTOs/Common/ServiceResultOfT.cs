namespace FeedForward.BLL.DTOs.Common;

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; private set; }

    public static ServiceResult<T> Success(T data) => new() { Succeeded = true, Data = data };

    // Carries a failure from another call (for example an OTP check) into this result type.
    public static ServiceResult<T> From(ServiceResult failure) => new()
    {
        Succeeded = false,
        ErrorType = failure.ErrorType,
        ErrorCode = failure.ErrorCode,
        RetryAfterSeconds = failure.RetryAfterSeconds,
        Extensions = failure.Extensions
    };

    public static new ServiceResult<T> Failure(ServiceErrorType type, string code, int? retryAfterSeconds = null) =>
        new() { Succeeded = false, ErrorType = type, ErrorCode = code, RetryAfterSeconds = retryAfterSeconds };

    public static new ServiceResult<T> Invalid(string code) => Failure(ServiceErrorType.Validation, code);
    public static new ServiceResult<T> Unauthorized(string code) => Failure(ServiceErrorType.Unauthorized, code);
    public static new ServiceResult<T> Forbidden(string code) => Failure(ServiceErrorType.Forbidden, code);
    public static new ServiceResult<T> NotFound(string code = Errors.ErrorCodes.NotFound) => Failure(ServiceErrorType.NotFound, code);
    public static new ServiceResult<T> Conflict(string code) => Failure(ServiceErrorType.Conflict, code);
    public static new ServiceResult<T> Unavailable(string code = Errors.ErrorCodes.ServiceUnavailable) => Failure(ServiceErrorType.ServiceUnavailable, code);

    // A conflict that carries extra data for the client (for example the new price breakdown).
    public static ServiceResult<T> ConflictWith(string code, string key, object? value)
    {
        var result = Failure(ServiceErrorType.Conflict, code);
        result.Extensions = new Dictionary<string, object?> { [key] = value };
        return result;
    }
}
