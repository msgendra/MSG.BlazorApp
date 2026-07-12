using FluentAssertions;
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Tests.Validators;

public class SendTestEmailRequestValidatorTests
{
    private readonly SendTestEmailRequestValidator _validator = new();

    [Fact]
    public void EmptyTo_FailsValidation()
    {
        var result = _validator.TestValidate(new SendTestEmailRequest { To = "" });
        result.ShouldHaveValidationErrorFor(x => x.To);
    }

    [Fact]
    public void MalformedTo_FailsValidation()
    {
        var result = _validator.TestValidate(new SendTestEmailRequest { To = "not-an-email" });
        result.ShouldHaveValidationErrorFor(x => x.To);
    }

    [Fact]
    public void ValidTo_PassesValidation()
    {
        var result = _validator.TestValidate(new SendTestEmailRequest { To = "admin@test.com" });
        result.ShouldNotHaveValidationErrorFor(x => x.To);
    }
}
