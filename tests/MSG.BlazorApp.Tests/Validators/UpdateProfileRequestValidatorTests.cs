using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Validators;

public class UpdateProfileRequestValidatorTests
{
    private readonly UpdateProfileRequestValidator _sut = new(MockHelpers.CreateLocalizer());

    [Fact]
    public void Valid_MinimalRequest_Passes()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe" };
        _sut.TestValidate(model).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void FirstName_Required_WhenEmpty(string? value)
    {
        var model = new UpdateProfileRequest { FirstName = value!, LastName = "Doe" };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.FirstName);
    }

    [Fact]
    public void FirstName_ReturnsError_WhenExceeds100Chars()
    {
        var model = new UpdateProfileRequest { FirstName = new string('A', 101), LastName = "Doe" };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.FirstName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void LastName_Required_WhenEmpty(string? value)
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = value! };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.LastName);
    }

    [Fact]
    public void PhoneNumber_Passes_WhenNull()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", PhoneNumber = null };
        _sut.TestValidate(model).ShouldNotHaveValidationErrorFor(x => x.PhoneNumber);
    }

    [Fact]
    public void PhoneNumber_Passes_WhenValidFormat()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", PhoneNumber = "+1 (555) 000-0000" };
        _sut.TestValidate(model).ShouldNotHaveValidationErrorFor(x => x.PhoneNumber);
    }

    [Fact]
    public void PhoneNumber_ReturnsError_WhenInvalidFormat()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", PhoneNumber = "abc" };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.PhoneNumber);
    }

    [Fact]
    public void BirthDate_Passes_WhenInPast()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", BirthDate = new DateOnly(1990, 1, 1) };
        _sut.TestValidate(model).ShouldNotHaveValidationErrorFor(x => x.BirthDate);
    }

    [Fact]
    public void BirthDate_ReturnsError_WhenInFuture()
    {
        var model = new UpdateProfileRequest
        {
            FirstName = "Jane", LastName = "Doe",
            BirthDate = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.BirthDate);
    }

    [Fact]
    public void BirthDate_Passes_WhenNull()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", BirthDate = null };
        _sut.TestValidate(model).ShouldNotHaveAnyValidationErrors();
    }
}
