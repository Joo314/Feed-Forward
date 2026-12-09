namespace FeedForward.BLL.Helpers;

// Patterns shared by the validators (SRS BR-12 and API conventions).
public static class InputRules
{
    // Egyptian mobile: 11 digits starting with 01.
    public const string PhonePattern = @"^01[0-9]{9}$";

    // At least 8 characters with a letter and a digit (BR-12).
    public const string PasswordPattern = @"^(?=.*[A-Za-z])(?=.*[0-9]).{8,100}$";

    // Free text: Arabic and English letters, digits, spaces and common punctuation only (LANGUAGE_NOT_ALLOWED).
    public const string ArabicEnglishTextPattern = @"^[؀-ۿa-zA-Z0-9\s.,'""\-()!?:;/&@#_،؛؟]*$";

    public const string OtpPattern = @"^[0-9]{6}$";
}
