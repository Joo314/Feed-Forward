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
    public const string EmailNotVerified = "EMAIL_NOT_VERIFIED";
    public const string EmailAlreadyVerified = "EMAIL_ALREADY_VERIFIED";
    public const string AccountInactive = "ACCOUNT_INACTIVE";
    public const string OtpInvalid = "OTP_INVALID";
    public const string OtpExpired = "OTP_EXPIRED";
    public const string OtpTooManyAttempts = "OTP_TOO_MANY_ATTEMPTS";
    public const string OtpResendTooSoon = "OTP_RESEND_TOO_SOON";
    public const string RefreshTokenInvalid = "REFRESH_TOKEN_INVALID";
    public const string CurrentPasswordWrong = "CURRENT_PASSWORD_WRONG";
    public const string CannotChangeOwnAccount = "CANNOT_CHANGE_OWN_ACCOUNT";

    // Cycle 2: meals, orders, payments, deliveries, photos.
    public const string AccountNotApproved = "ACCOUNT_NOT_APPROVED";
    public const string PriceNotBelowOriginal = "PRICE_NOT_BELOW_ORIGINAL";
    public const string PickupWindowInvalid = "PICKUP_WINDOW_INVALID";
    public const string PickupInPast = "PICKUP_IN_PAST";
    public const string MealHasOrders = "MEAL_HAS_ORDERS";
    public const string MealNotAvailable = "MEAL_NOT_AVAILABLE";
    public const string OutOfStock = "OUT_OF_STOCK";
    public const string MixedRestaurants = "MIXED_RESTAURANTS";
    public const string DuplicateItem = "DUPLICATE_ITEM";
    public const string PickupTooSoon = "PICKUP_TOO_SOON";
    public const string NoCommonPickupWindow = "NO_COMMON_PICKUP_WINDOW";
    public const string TotalChanged = "TOTAL_CHANGED";
    public const string RecommendationInvalid = "RECOMMENDATION_INVALID";
    public const string PaymentWindowClosed = "PAYMENT_WINDOW_CLOSED";
    public const string InvalidSignature = "INVALID_SIGNATURE";
    public const string OrderAlreadyTaken = "ORDER_ALREADY_TAKEN";
    public const string LocationNotAllowed = "LOCATION_NOT_ALLOWED";
    public const string CaptureTokenInvalid = "CAPTURE_TOKEN_INVALID";
    public const string CaptureTokenExpired = "CAPTURE_TOKEN_EXPIRED";
    public const string TooManyPhotoAttempts = "TOO_MANY_PHOTO_ATTEMPTS";
    public const string FileRequired = "FILE_REQUIRED";
    public const string FileTypeNotAllowed = "FILE_TYPE_NOT_ALLOWED";
    public const string FileTooLarge = "FILE_TOO_LARGE";
    public const string ImageInvalid = "IMAGE_INVALID";
    public const string ProofAlreadyAccepted = "PROOF_ALREADY_ACCEPTED";
    public const string ReportWindowClosed = "REPORT_WINDOW_CLOSED";
    public const string ReportAlreadyExists = "REPORT_ALREADY_EXISTS";
    public const string AmountTooSmall = "AMOUNT_TOO_SMALL";
    public const string InsufficientCredit = "INSUFFICIENT_CREDIT";
    public const string AreaNotAvailable = "AREA_NOT_AVAILABLE";
    public const string AreaNameTaken = "AREA_NAME_TAKEN";
    public const string ProviderHasDebt = "PROVIDER_HAS_DEBT";
    public const string WeightsMustSumToOne = "WEIGHTS_MUST_SUM_TO_ONE";
    public const string RefundRefused = "REFUND_REFUSED";
}
