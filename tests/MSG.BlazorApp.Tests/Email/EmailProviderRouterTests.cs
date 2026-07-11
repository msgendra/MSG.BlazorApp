using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Infrastructure.Email;

namespace MSG.BlazorApp.Tests.Email;

public class EmailProviderRouterTests
{
    private readonly Mock<IParameterService> _parameterService = new();
    private readonly Mock<IEmailSender> _smtpSender = new();
    private readonly Mock<IEmailSender> _sendGridSender = new();
    private readonly EmailProviderRouter _sut;

    public EmailProviderRouterTests()
    {
        _sut = new EmailProviderRouter(_parameterService.Object, _smtpSender.Object, _sendGridSender.Object);
    }

    [Fact]
    public async Task SendAsync_RoutesToSendGrid_WhenApiKeyPresent()
    {
        var settings = new EmailSettingsDto { SendGrid = new SendGridSettingsDto { ApiKey = "key" } };
        _parameterService.Setup(s => s.GetEmailSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<EmailSettingsDto>.Ok(settings));

        await _sut.SendAsync("to@test.com", "Subject", "<p>Body</p>");

        _sendGridSender.Verify(s => s.SendAsync(settings, "to@test.com", "Subject", "<p>Body</p>", It.IsAny<CancellationToken>()), Times.Once);
        _smtpSender.Verify(s => s.SendAsync(It.IsAny<EmailSettingsDto>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SendAsync_RoutesToSmtp_WhenApiKeyEmpty()
    {
        var settings = new EmailSettingsDto { SendGrid = new SendGridSettingsDto { ApiKey = "" } };
        _parameterService.Setup(s => s.GetEmailSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<EmailSettingsDto>.Ok(settings));

        await _sut.SendAsync("to@test.com", "Subject", "<p>Body</p>");

        _smtpSender.Verify(s => s.SendAsync(settings, "to@test.com", "Subject", "<p>Body</p>", It.IsAny<CancellationToken>()), Times.Once);
        _sendGridSender.Verify(s => s.SendAsync(It.IsAny<EmailSettingsDto>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SendAsync_FallsBackToSmtpWithDefaultSettings_WhenParameterServiceFails()
    {
        _parameterService.Setup(s => s.GetEmailSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<EmailSettingsDto>.Fail("db down"));

        await _sut.SendAsync("to@test.com", "Subject", "<p>Body</p>");

        _smtpSender.Verify(s => s.SendAsync(
            It.Is<EmailSettingsDto>(d => d.SendGrid.ApiKey == string.Empty),
            "to@test.com", "Subject", "<p>Body</p>", It.IsAny<CancellationToken>()), Times.Once);
    }
}
