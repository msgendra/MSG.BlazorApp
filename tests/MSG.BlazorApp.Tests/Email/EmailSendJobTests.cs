using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Email;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Tests.Email;

public class EmailSendJobTests
{
    private readonly Mock<IEmailProvider> _provider = new();
    private readonly Mock<IEmailTemplateService> _templates = new();
    private readonly EmailSendJob _sut;

    public EmailSendJobTests()
    {
        var emailSettings = Options.Create(new EmailSettings
        {
            AppBaseUrl = "https://localhost:5001",
            FromAddress = "noreply@test.com",
            FromName = "Test App",
        });
        _sut = new EmailSendJob(_provider.Object, _templates.Object, emailSettings, new Mock<ILogger<EmailSendJob>>().Object);
    }

    [Fact]
    public async Task SendWelcomeEmailAsync_RendersWelcomeTemplateAndSendsEmail()
    {
        _templates
            .Setup(t => t.RenderAsync("welcome", It.IsAny<object>(), "es"))
            .ReturnsAsync("<p>Bienvenido</p>");

        await _sut.SendWelcomeEmailAsync("to@test.com", "John", "es", "https://localhost/reset-password?email=x&token=y", CancellationToken.None);

        _templates.Verify(t => t.RenderAsync("welcome", It.IsAny<object>(), "es"), Times.Once);
        _provider.Verify(p => p.SendAsync("to@test.com", "Bienvenido", "<p>Bienvenido</p>", CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task SendPasswordResetEmailAsync_RendersPasswordResetTemplateAndSendsEmail()
    {
        _templates
            .Setup(t => t.RenderAsync("password-reset", It.IsAny<object>(), "en-US"))
            .ReturnsAsync("<p>Reset</p>");

        await _sut.SendPasswordResetEmailAsync("to@test.com", "John", "https://reset", "en-US", CancellationToken.None);

        _templates.Verify(t => t.RenderAsync("password-reset", It.IsAny<object>(), "en-US"), Times.Once);
        _provider.Verify(p => p.SendAsync("to@test.com", "Reset your password", "<p>Reset</p>", CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task SendGenericEmailAsync_PassesCallerSubjectDirectlyToProvider()
    {
        _templates
            .Setup(t => t.RenderAsync("generic", It.IsAny<object>(), "es"))
            .ReturnsAsync("<p>Generic</p>");

        await _sut.SendGenericEmailAsync("to@test.com", "Custom Subject", "Title", "Body", "es", CancellationToken.None);

        _provider.Verify(p => p.SendAsync("to@test.com", "Custom Subject", "<p>Generic</p>", CancellationToken.None), Times.Once);
    }
}
