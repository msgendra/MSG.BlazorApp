using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using Moq;
using MSG.BlazorApp.Infrastructure.Jobs;

namespace MSG.BlazorApp.Tests.Jobs;

public class LogFailedJobsFilterTests
{
    [Fact]
    public void OnStateElection_LogsError_WhenCandidateStateIsFailed()
    {
        var logger = new Mock<ILogger<LogFailedJobsFilter>>();
        var sut = new LogFailedJobsFilter(logger.Object);
        var ex = new InvalidOperationException("job blew up");
        var failedState = new FailedState(ex);

        var backgroundJob = new BackgroundJob("job-1", Job.FromExpression(() => DummyMethod()), DateTime.UtcNow);
        var storage = new Mock<JobStorage>();
        var connection = new Mock<IStorageConnection>();
        var transaction = new Mock<IWriteOnlyTransaction>();
        var applyContext = new ApplyStateContext(
            storage.Object, connection.Object, transaction.Object, backgroundJob, failedState, null!);
        var context = new ElectStateContext(applyContext, null!);

        sut.OnStateElection(context);

        logger.Verify(l => l.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            ex,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public void OnStateElection_DoesNothing_WhenCandidateStateIsNotFailed()
    {
        var logger = new Mock<ILogger<LogFailedJobsFilter>>();
        var sut = new LogFailedJobsFilter(logger.Object);
        var succeededState = new SucceededState(null, 0, 0);

        var backgroundJob = new BackgroundJob("job-2", Job.FromExpression(() => DummyMethod()), DateTime.UtcNow);
        var storage = new Mock<JobStorage>();
        var connection = new Mock<IStorageConnection>();
        var transaction = new Mock<IWriteOnlyTransaction>();
        var applyContext = new ApplyStateContext(
            storage.Object, connection.Object, transaction.Object, backgroundJob, succeededState, null!);
        var context = new ElectStateContext(applyContext, null!);

        sut.OnStateElection(context);

        logger.Verify(l => l.Log(
            It.IsAny<LogLevel>(),
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Never);
    }

    [SuppressMessage("xUnit", "xUnit1013", Justification = "Used as a Hangfire job method reference, not a test method.")]
    public static void DummyMethod() { }
}
