using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Validators;

public class CreateUserRequestValidatorTests
{
    private readonly CreateUserRequestValidator _validator = new(MockHelpers.CreateLocalizer());

    private static CreateUserRequest ValidRequest() => new()
    {
        FirstName = "Jane",
        LastName = "Smith",
        Email = "jane@test.com",
        Password = "SecurePass1",
        ConfirmPassword = "SecurePass1",
        Role = "User"
    };

    [Fact]
    public void Should_NotHaveErrors_When_ValidRequest()
    {
        _validator.TestValidate(ValidRequest()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_FirstName_IsEmpty()
    {
        var req = ValidRequest(); req.FirstName = "";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.FirstName);
    }

    [Fact]
    public void Should_HaveError_When_Email_Invalid()
    {
        var req = ValidRequest(); req.Email = "not-valid";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void Should_HaveError_When_Passwords_Mismatch()
    {
        var req = ValidRequest(); req.ConfirmPassword = "Wrong1Pass";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ConfirmPassword);
    }
}
