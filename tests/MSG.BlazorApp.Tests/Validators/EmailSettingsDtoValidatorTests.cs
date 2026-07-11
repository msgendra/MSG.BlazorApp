using FluentAssertions;
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Tests.Validators;

public class EmailSettingsDtoValidatorTests
{
    private readonly EmailSettingsDtoValidator _validator = new();

    [Fact]
    public void EmptyDto_IsValid()
    {
        var result = _validator.TestValidate(new EmailSettingsDto());
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void InvalidFromAddress_FailsValidation()
    {
        var result = _validator.TestValidate(new EmailSettingsDto { FromAddress = "not-an-email" });
        result.ShouldHaveValidationErrorFor(x => x.FromAddress);
    }

    [Fact]
    public void PortOutOfRange_FailsValidation()
    {
        var result = _validator.TestValidate(new EmailSettingsDto { Smtp = new SmtpSettingsDto { Port = 70000 } });
        result.ShouldHaveValidationErrorFor(x => x.Smtp.Port);
    }

    [Fact]
    public void SmtpUsernameSet_WithoutHost_FailsValidation()
    {
        var result = _validator.TestValidate(new EmailSettingsDto
        {
            Smtp = new SmtpSettingsDto { Username = "someone" }
        });
        result.ShouldHaveValidationErrorFor(x => x.Smtp.Host);
    }

    [Fact]
    public void SmtpHostProvided_WithUsername_IsValid()
    {
        var result = _validator.TestValidate(new EmailSettingsDto
        {
            Smtp = new SmtpSettingsDto { Host = "smtp.test.com", Username = "someone" }
        });
        result.ShouldNotHaveValidationErrorFor(x => x.Smtp.Host);
    }
}
