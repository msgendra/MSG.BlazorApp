using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using MSG.BlazorApp.Api;

namespace MSG.BlazorApp.Tests.Api;

public class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task TryHandleAsync_LogsExceptionAndReturnsProblemDetails()
    {
        var logger = new Mock<ILogger<GlobalExceptionHandler>>();
        var sut = new GlobalExceptionHandler(logger.Object);
        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();
        var ex = new InvalidOperationException("boom");

        var handled = await sut.TryHandleAsync(httpContext, ex, CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(500);
        logger.Verify(l => l.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            ex,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
