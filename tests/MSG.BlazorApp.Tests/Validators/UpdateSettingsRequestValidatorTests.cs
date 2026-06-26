using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Validators;

public class UpdateSettingsRequestValidatorTests
{
    private readonly UpdateSettingsRequestValidator _sut = new(MockHelpers.CreateLocalizer());

    [Theory]
    [InlineData("es")]
    [InlineData("en-US")]
    public void CultureCode_Valid_WhenSupported(string code)
    {
        var model = new UpdateSettingsRequest { CultureCode = code };
        _sut.TestValidate(model).ShouldNotHaveValidationErrorFor(x => x.CultureCode);
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("")]
    [InlineData("en")]
    [InlineData("zh-CN")]
    public void CultureCode_Invalid_WhenUnsupported(string code)
    {
        var model = new UpdateSettingsRequest { CultureCode = code };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.CultureCode);
    }
}
