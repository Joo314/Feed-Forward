namespace FeedForward.BLL.Errors;

// Every error code the API can return (joo-api-error-standard). Stable: never rename a code the UI uses.
public static class ErrorCodes
{
    // General
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string Forbidden = "FORBIDDEN";
    public const string NotFound = "NOT_FOUND";
    public const string InvalidState = "INVALID_STATE";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string RateLimited = "RATE_LIMITED";
    public const string InternalError = "INTERNAL_ERROR";
    public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";

    // Field errors (keys under "errors")
    public const string Required = "REQUIRED";
    public const string TooShort = "TOO_SHORT";
    public const string TooLong = "TOO_LONG";
    public const string OutOfRange = "OUT_OF_RANGE";
    public const string InvalidValue = "INVALID_VALUE";
    public const string EmailInvalid = "EMAIL_INVALID";
    public const string PhoneInvalid = "PHONE_INVALID";
    public const string PasswordWeak = "PASSWORD_WEAK";
    public const string LanguageNotAllowed = "LANGUAGE_NOT_ALLOWED";
    public const string OtpFormat = "OTP_FORMAT";

    // Accounts and auth (FR-01, FR-02)
    public const string EmailTaken = "EMAIL_TAKEN";
    public const string PhoneTaken = "PHONE_TAKEN";
    public const string AdminCodeInvalid = "ADMIN_CODE_INVALID";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string PhoneNotVerified = "PHONE_NOT_VERIFIED";
    public const string PhoneAlreadyVerified = "PHONE_ALREADY_VERIFIED";
    public const string AccountInactive = "ACCOUNT_INACTIVE";
    public const string OtpInvalid = "OTP_INVALID";
    public const string OtpExpired = "OTP_EXPIRED";
    public const string OtpTooManyAttempts = "OTP_TOO_MANY_ATTEMPTS";
    public const string OtpResendTooSoon = "OTP_RESEND_TOO_SOON";
    public const string RefreshTokenInvalid = "REFRESH_TOKEN_INVALID";
    public const string CurrentPasswordWrong = "CURRENT_PASSWORD_WRONG";
    public const string CannotChangeOwnAccount = "CANNOT_CHANGE_OWN_ACCOUNT";
}
