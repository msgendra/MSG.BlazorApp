using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using MSG.BlazorApp.Infrastructure.Common;

namespace MSG.BlazorApp.Tests.Common;

public class ServiceExecutionTests
{
    [Fact]
    public void LogAndFail_Generic_LogsExceptionAndReturnsGenericMessage()
    {
        var logger = new Mock<ILogger<ServiceExecutionTests>>();
        var ex = new InvalidOperationException("raw db message");

        var result = ServiceExecution.LogAndFail<string>(logger.Object, ex, "TestOperation");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("An unexpected error occurred. Please try again.");
        result.Message.Should().NotContain("raw db message");
        logger.Verify(l => l.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            ex,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public void LogAndFail_NonGeneric_LogsExceptionAndReturnsGenericMessage()
    {
        var logger = new Mock<ILogger<ServiceExecutionTests>>();
        var ex = new InvalidOperationException("raw db message");

        var result = ServiceExecution.LogAndFail(logger.Object, ex, "TestOperation");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("An unexpected error occurred. Please try again.");
        logger.Verify(l => l.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            ex,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
