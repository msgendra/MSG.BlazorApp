using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Validators;

public class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new(MockHelpers.CreateLocalizer());

    private static RegisterRequest ValidRequest() => new()
    {
        FirstName = "John",
        LastName = "Doe",
        Email = "john@test.com",
        Password = "SecurePass1",
        ConfirmPassword = "SecurePass1"
    };

    [Fact]
    public void Should_NotHaveErrors_When_ValidRequest()
    {
        _validator.TestValidate(ValidRequest()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_Password_TooShort()
    {
        var req = ValidRequest(); req.Password = "Ab1"; req.ConfirmPassword = "Ab1";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Should_HaveError_When_Password_NoUppercase()
    {
        var req = ValidRequest(); req.Password = "securepass1"; req.ConfirmPassword = "securepass1";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Should_HaveError_When_ConfirmPassword_Mismatch()
    {
        var req = ValidRequest(); req.ConfirmPassword = "Different1";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ConfirmPassword);
    }

    [Fact]
    public void Should_HaveError_When_Email_Invalid()
    {
        var req = ValidRequest(); req.Email = "bad-email";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Email);
    }
}
