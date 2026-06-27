using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Tests.Validators;

public class CreateUserRequestValidatorTests
{
    private readonly CreateUserRequestValidator _validator = new();

    private static CreateUserRequest ValidRequest() => new()
    {
        FirstName = "Jane",
        LastName = "Smith",
        Email = "jane@test.com",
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
    public void Should_HaveError_When_Role_IsEmpty()
    {
        var req = ValidRequest(); req.Role = "";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Role);
    }
}
