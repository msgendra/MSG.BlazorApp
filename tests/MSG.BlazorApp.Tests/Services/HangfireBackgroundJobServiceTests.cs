using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class HangfireBackgroundJobServiceTests
{
    private readonly Mock<IBackgroundJobClient> _client = new();
    private readonly Mock<IRecurringJobManager> _recurring = new();
    private readonly HangfireBackgroundJobService _sut;

    public HangfireBackgroundJobServiceTests()
    {
        _sut = new HangfireBackgroundJobService(_client.Object, _recurring.Object);
    }

    [Fact]
    public void Enqueue_DelegatesToBackgroundJobClient()
    {
        _client
            .Setup(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()))
            .Returns("job-1");

        var jobId = _sut.Enqueue<IEmailProvider>(x => x.SendAsync("a@b.com", "Subject", "<p>Body</p>", CancellationToken.None));

        jobId.Should().Be("job-1");
        _client.Verify(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once);
    }

    [Fact]
    public void Schedule_WithTimeSpan_DelegatesToBackgroundJobClient()
    {
        _client
            .Setup(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()))
            .Returns("job-2");

        var jobId = _sut.Schedule<IEmailProvider>(
            x => x.SendAsync("a@b.com", "Subject", "<p>Body</p>", CancellationToken.None),
            TimeSpan.FromMinutes(30));

        jobId.Should().Be("job-2");
        _client.Verify(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once);
    }

    [Fact]
    public void Schedule_WithDateTimeOffset_DelegatesToBackgroundJobClient()
    {
        _client
            .Setup(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()))
            .Returns("job-3");

        var jobId = _sut.Schedule<IEmailProvider>(
            x => x.SendAsync("a@b.com", "Subject", "<p>Body</p>", CancellationToken.None),
            DateTimeOffset.UtcNow.AddHours(1));

        jobId.Should().Be("job-3");
        _client.Verify(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once);
    }

    [Fact]
    public void AddOrUpdateRecurring_DelegatesToRecurringJobManager()
    {
        var cron = Cron.Daily();

        _sut.AddOrUpdateRecurring<IEmailProvider>(
            "test-job",
            x => x.SendAsync("a@b.com", "Subject", "<p>Body</p>", CancellationToken.None),
            cron);

        _recurring.Verify(
            r => r.AddOrUpdate(
                "test-job",
                It.IsAny<Job>(),
                cron,
                It.IsAny<RecurringJobOptions>()),
            Times.Once);
    }

    [Fact]
    public void RemoveRecurringIfExists_DelegatesToRecurringJobManager()
    {
        _sut.RemoveRecurringIfExists("test-job");

        _recurring.Verify(r => r.RemoveIfExists("test-job"), Times.Once);
    }
}
