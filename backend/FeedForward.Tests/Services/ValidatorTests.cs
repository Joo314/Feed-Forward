using FeedForward.BLL.Errors;
using FeedForward.BLL.Validators;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;

namespace FeedForward.Tests.Services;

// BR-12 input rules on the registration DTO.
public class ValidatorTests
{
    private readonly RegisterUserRequestValidator _validator = new();

    [Theory]
    [InlineData("short1", ErrorCodes.PasswordWeak)]
    [InlineData("onlyletters", ErrorCodes.PasswordWeak)]
    [InlineData("12345678", ErrorCodes.PasswordWeak)]
    public void Password_needs_8_chars_with_a_letter_and_a_digit(string password, string code)
    {
        var request = TestData.Donor();
        request.Password = password;

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, e => e.PropertyName == "Password" && e.ErrorCode == code);
    }

    [Theory]
    [InlineData("0111111111")]
    [InlineData("02111111111")]
    [InlineData("+201111111111")]
    public void Phone_must_be_an_Egyptian_mobile(string phone)
    {
        var request = TestData.Donor(phone: phone);

        Assert.Contains(_validator.Validate(request).Errors, e => e.PropertyName == "Phone" && e.ErrorCode == ErrorCodes.PhoneInvalid);
    }

    [Fact]
    public void Name_in_another_language_is_rejected()
    {
        var request = TestData.Donor();
        request.Name = "Иван Петров";

        Assert.Contains(_validator.Validate(request).Errors, e => e.PropertyName == "Name" && e.ErrorCode == ErrorCodes.LanguageNotAllowed);
    }

    [Fact]
    public void Arabic_and_English_names_are_accepted()
    {
        var request = TestData.Donor();
        request.Name = "أحمد Ali";

        Assert.True(_validator.Validate(request).IsValid);
    }

    [Fact]
    public void Restaurant_needs_its_location()
    {
        var request = TestData.Restaurant();
        request.Latitude = null;
        request.Longitude = 200m;

        var errors = _validator.Validate(request).Errors;

        Assert.Contains(errors, e => e.PropertyName == "Latitude" && e.ErrorCode == ErrorCodes.Required);
        Assert.Contains(errors, e => e.PropertyName == "Longitude" && e.ErrorCode == ErrorCodes.OutOfRange);
    }

    [Fact]
    public void Provider_needs_a_vehicle_type()
    {
        var request = TestData.Provider();
        request.VehicleType = null;

        Assert.Contains(_validator.Validate(request).Errors, e => e.PropertyName == "VehicleType");
    }

    [Fact]
    public void Admin_needs_the_admin_code()
    {
        var request = TestData.Donor();
        request.Role = UserRole.Admin;

        Assert.Contains(_validator.Validate(request).Errors, e => e.PropertyName == "AdminCode");
    }
}
