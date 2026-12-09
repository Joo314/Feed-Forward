using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// Shared rules, matching the database lengths in FeedForward.DAL. Every rule sets an error key
// (.WithErrorCode) that the frontend turns into an Arabic message under the field.
public static class RuleBuilderExtensions
{
    // Required free text, Arabic / English only, within the column length.
    public static IRuleBuilderOptions<T, string?> ValidText<T>(this IRuleBuilder<T, string?> rule, int min, int max) =>
        rule.NotEmpty().WithErrorCode(ErrorCodes.Required)
            .MinimumLength(min).WithErrorCode(ErrorCodes.TooShort)
            .MaximumLength(max).WithErrorCode(ErrorCodes.TooLong)
            .Matches(InputRules.ArabicEnglishTextPattern).WithErrorCode(ErrorCodes.LanguageNotAllowed);

    // Optional free text: checked only when given.
    public static IRuleBuilderOptions<T, string?> OptionalText<T>(this IRuleBuilder<T, string?> rule, int max) =>
        rule.MaximumLength(max).WithErrorCode(ErrorCodes.TooLong)
            .Matches(InputRules.ArabicEnglishTextPattern).WithErrorCode(ErrorCodes.LanguageNotAllowed);

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithErrorCode(ErrorCodes.Required)
            .MaximumLength(150).WithErrorCode(ErrorCodes.TooLong)
            .EmailAddress().WithErrorCode(ErrorCodes.EmailInvalid);

    public static IRuleBuilderOptions<T, string> ValidPhone<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithErrorCode(ErrorCodes.Required)
            .Matches(InputRules.PhonePattern).WithErrorCode(ErrorCodes.PhoneInvalid);

    public static IRuleBuilderOptions<T, string> ValidPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithErrorCode(ErrorCodes.Required)
            .Matches(InputRules.PasswordPattern).WithErrorCode(ErrorCodes.PasswordWeak);

    public static IRuleBuilderOptions<T, string> ValidOtp<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithErrorCode(ErrorCodes.Required)
            .Matches(InputRules.OtpPattern).WithErrorCode(ErrorCodes.OtpFormat);

    public static IRuleBuilderOptions<T, decimal?> ValidLatitude<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.NotNull().WithErrorCode(ErrorCodes.Required)
            .InclusiveBetween(-90m, 90m).WithErrorCode(ErrorCodes.OutOfRange);

    public static IRuleBuilderOptions<T, decimal?> ValidLongitude<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.NotNull().WithErrorCode(ErrorCodes.Required)
            .InclusiveBetween(-180m, 180m).WithErrorCode(ErrorCodes.OutOfRange);
}
