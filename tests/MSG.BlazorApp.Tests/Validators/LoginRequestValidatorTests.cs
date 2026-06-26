using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Tests.Validators;

public class LoginRequestValidatorTests
{
    private readonly LoginRequestValidator _validator = new();

    [Fact]
    public void Should_HaveError_When_Email_IsEmpty()
    {
        var result = _validator.TestValidate(new LoginRequest { Email = "", Password = "Pass1word!" });
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void Should_HaveError_When_Email_IsInvalid()
    {
        var result = _validator.TestValidate(new LoginRequest { Email = "notanemail", Password = "Pass1word!" });
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void Should_HaveError_When_Password_IsEmpty()
    {
        var result = _validator.TestValidate(new LoginRequest { Email = "user@test.com", Password = "" });
        result.ShouldHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Should_NotHaveErrors_When_ValidRequest()
    {
        var result = _validator.TestValidate(new LoginRequest { Email = "user@test.com", Password = "Pass1word!" });
        result.ShouldNotHaveAnyValidationErrors();
    }
}
