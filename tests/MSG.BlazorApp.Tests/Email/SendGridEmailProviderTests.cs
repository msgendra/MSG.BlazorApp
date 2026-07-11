using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Infrastructure.Email;

namespace MSG.BlazorApp.Tests.Email;

public class SendGridEmailProviderTests
{
    private static (SendGridEmailProvider sut, Mock<HttpMessageHandler> handler) CreateSut(HttpStatusCode statusCode)
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(statusCode) { Content = new StringContent(string.Empty) });

        var httpClient = new HttpClient(handler.Object);
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient("SendGrid")).Returns(httpClient);

        var sut = new SendGridEmailProvider(factory.Object, NullLogger<SendGridEmailProvider>.Instance);
        return (sut, handler);
    }

    private static EmailSettingsDto Settings() => new()
    {
        FromAddress = "noreply@test.com",
        FromName = "Test App",
        SendGrid = new SendGridSettingsDto { ApiKey = "test-key" }
    };

    [Fact]
    public async Task SendAsync_SendsMessageViaHttpClient()
    {
        var (sut, handler) = CreateSut(HttpStatusCode.Accepted);

        await sut.SendAsync(Settings(), "to@test.com", "Test Subject", "<p>Hello</p>");

        handler.Protected().Verify(
            "SendAsync", Times.Once(),
            ItExpr.Is<HttpRequestMessage>(r => r.RequestUri!.ToString().Contains("mail/send")),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task SendAsync_ThrowsOnErrorStatusCode()
    {
        var (sut, _) = CreateSut(HttpStatusCode.BadRequest);

        var act = async () => await sut.SendAsync(Settings(), "to@test.com", "Test Subject", "<p>Hello</p>");

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
