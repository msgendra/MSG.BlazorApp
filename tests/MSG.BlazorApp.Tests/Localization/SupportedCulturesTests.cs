using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Localization;

public class SupportedCulturesTests
{
    [Fact]
    public void Default_Is_Spanish() =>
        Assert.Equal("es", SupportedCultures.Default);

    [Fact]
    public void All_Contains_Spanish() =>
        Assert.Contains("es", SupportedCultures.All);

    [Fact]
    public void All_Contains_English() =>
        Assert.Contains("en-US", SupportedCultures.All);

    [Fact]
    public void Default_Is_In_All() =>
        Assert.Contains(SupportedCultures.Default, SupportedCultures.All);

    [Fact]
    public void UserSettingsDto_DefaultCultureCode_IsSpanish() =>
        Assert.Equal("es", new MSG.BlazorApp.Contracts.Users.UserSettingsDto().CultureCode);

    [Fact]
    public void UpdateSettingsRequest_DefaultCultureCode_IsSpanish() =>
        Assert.Equal("es", new MSG.BlazorApp.Contracts.Users.UpdateSettingsRequest().CultureCode);

    [Fact]
    public void UserSettingsSerializer_RoundTrip_PreservesCultureCode()
    {
        var settings = new MSG.BlazorApp.Contracts.Users.UserSettingsDto { CultureCode = "en-US" };
        var json = MSG.BlazorApp.Contracts.Users.UserSettingsSerializer.Serialize(settings);
        var result = MSG.BlazorApp.Contracts.Users.UserSettingsSerializer.Deserialize(json);
        Assert.Equal("en-US", result.CultureCode);
    }

    [Fact]
    public void UserSettingsSerializer_OldJson_DefaultsCultureCode()
    {
        // JSON without CultureCode field — simulates existing stored settings
        const string oldJson = """{"Theme":"Indigo","IsDarkMode":false,"SnackbarPosition":"TopRight","FontFamily":"Roboto"}""";
        var result = MSG.BlazorApp.Contracts.Users.UserSettingsSerializer.Deserialize(oldJson);
        Assert.Equal("es", result.CultureCode);
    }
}
