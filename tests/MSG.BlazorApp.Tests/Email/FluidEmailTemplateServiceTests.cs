using FluentAssertions;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Models.Email;
using MSG.BlazorApp.Infrastructure.Email;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Tests.Email;

public class FluidEmailTemplateServiceTests : IDisposable
{
    private readonly string _tempDir;

    public FluidEmailTemplateServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private FluidEmailTemplateService CreateSut() =>
        new(Options.Create(new EmailSettings { TemplatesPath = _tempDir }));

    [Fact]
    public async Task RenderAsync_RendersModelPropertiesIntoOutput()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_tempDir, "welcome.es.liquid"),
            "<p>Hola {{ displayName }}, url: {{ setPasswordUrl }}</p>");

        var model = new WelcomeEmailModel("Ana", "MSG Admin", "https://localhost/set-password");
        var result = await CreateSut().RenderAsync("welcome", model, "es");

        result.Should().Contain("Ana");
        result.Should().Contain("https://localhost/set-password");
    }

    [Fact]
    public async Task RenderAsync_FallsBackToEs_WhenRequestedCultureFileMissing()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_tempDir, "welcome.es.liquid"),
            "<p>Hola {{ displayName }}</p>");
        // No welcome.fr.liquid

        var model = new WelcomeEmailModel("Ana", "MSG Admin", "https://localhost/set-password");
        var result = await CreateSut().RenderAsync("welcome", model, "fr");

        result.Should().Contain("Hola Ana");
    }

    [Fact]
    public async Task RenderAsync_ThrowsFileNotFoundException_WhenTemplateDoesNotExist()
    {
        var model = new WelcomeEmailModel("Ana", "MSG Admin", "https://localhost/set-password");

        var act = async () => await CreateSut().RenderAsync("nonexistent", model, "es");

        await act.Should().ThrowAsync<FileNotFoundException>();
    }
}
