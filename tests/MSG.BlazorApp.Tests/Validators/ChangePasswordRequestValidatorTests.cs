using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Validators;

public class ChangePasswordRequestValidatorTests
{
    private readonly ChangePasswordRequestValidator _sut = new(MockHelpers.CreateLocalizer());

    private static ChangePasswordRequest Valid() => new()
    {
        CurrentPassword = "OldPass1",
        NewPassword = "NewPass1A",
        ConfirmNewPassword = "NewPass1A"
    };

    [Fact]
    public void Valid_Request_Passes()
    {
        _sut.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CurrentPassword_ReturnsError_WhenEmpty()
    {
        var model = Valid();
        model.CurrentPassword = "";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.CurrentPassword);
    }

    [Fact]
    public void NewPassword_ReturnsError_WhenTooShort()
    {
        var model = Valid();
        model.NewPassword = "Short1A";
        model.ConfirmNewPassword = "Short1A";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void NewPassword_ReturnsError_WhenNoUppercase()
    {
        var model = Valid();
        model.NewPassword = "nouppercase1";
        model.ConfirmNewPassword = "nouppercase1";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void NewPassword_ReturnsError_WhenNoDigit()
    {
        var model = Valid();
        model.NewPassword = "NoDigitsHereA";
        model.ConfirmNewPassword = "NoDigitsHereA";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void NewPassword_ReturnsError_WhenNoLowercase()
    {
        var model = Valid();
        model.NewPassword = "NOLOWERCASE1";
        model.ConfirmNewPassword = "NOLOWERCASE1";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void ConfirmNewPassword_ReturnsError_WhenMismatch()
    {
        var model = Valid();
        model.ConfirmNewPassword = "DifferentPass1A";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.ConfirmNewPassword);
    }
}
