using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Infrastructure.Email;
using MSG.BlazorApp.Infrastructure.Settings;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace MSG.BlazorApp.Tests.Email;

public class SendGridEmailProviderTests
{
    private readonly Mock<ISendGridClient> _client = new();
    private readonly SendGridEmailProvider _sut;

    public SendGridEmailProviderTests()
    {
        var emailSettings = Options.Create(new EmailSettings
        {
            FromAddress = "noreply@test.com",
            FromName = "Test App",
        });
        _sut = new SendGridEmailProvider(_client.Object, emailSettings, NullLogger<SendGridEmailProvider>.Instance);
    }

    [Fact]
    public async Task SendAsync_SendsMessageViaClient()
    {
        _client
            .Setup(c => c.SendEmailAsync(It.IsAny<SendGridMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Response(HttpStatusCode.Accepted, null, null));

        await _sut.SendAsync("to@test.com", "Test Subject", "<p>Hello</p>");

        _client.Verify(c => c.SendEmailAsync(
            It.Is<SendGridMessage>(m =>
                m.From.Email == "noreply@test.com" &&
                m.Subject == "Test Subject"),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
