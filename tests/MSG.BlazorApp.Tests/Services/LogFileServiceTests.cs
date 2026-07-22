using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class LogFileServiceTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _logsDir;
    private readonly LogFileService _sut;

    public LogFileServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        _logsDir = Path.Combine(_tempRoot, "Logs");
        Directory.CreateDirectory(_logsDir);

        var envMock = new Mock<IHostEnvironment>();
        envMock.Setup(e => e.ContentRootPath).Returns(_tempRoot);

        var config = new ConfigurationBuilder().Build();
        _sut = new LogFileService(envMock.Object, config, NullLogger<LogFileService>.Instance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    private void WriteLogFile(string filename, params string[] lines) =>
        File.WriteAllLines(Path.Combine(_logsDir, filename), lines);

    private static string EntryLine(DateTimeOffset ts, string level, string message) =>
        $"{ts:yyyy-MM-dd HH:mm:ss.fff} +00:00 [{level}] {message}";

    [Fact]
    public void GetAvailableLevels_ReturnsExpectedLevels()
    {
        var levels = _sut.GetAvailableLevels();
        levels.Should().Contain(["ERR", "WRN", "INF", "FTL"]);
    }

    [Fact]
    public async Task GetLogEntriesAsync_EmptyDirectory_ReturnsEmpty()
    {
        var result = await _sut.GetLogEntriesAsync(0, 25);

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().BeEmpty();
        result.Data.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task GetLogEntriesAsync_ParsesBasicEntry()
    {
        var now = DateTimeOffset.UtcNow;
        WriteLogFile($"log-{now:yyyyMMdd}.txt",
            EntryLine(now, "ERR", "Test error message"));

        var result = await _sut.GetLogEntriesAsync(0, 25);

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].Level.Should().Be("ERR");
        result.Data.Items[0].Message.Should().Be("Test error message");
    }

    [Fact]
    public async Task GetLogEntriesAsync_ParsesEntryWithException()
    {
        var now = DateTimeOffset.UtcNow;
        WriteLogFile($"log-{now:yyyyMMdd}.txt",
            EntryLine(now, "ERR", "Error with exception"),
            "System.Exception: Something went wrong",
            "   at Namespace.Class.Method()");

        var result = await _sut.GetLogEntriesAsync(0, 25);

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].HasException.Should().BeTrue();
        result.Data.Items[0].Exception.Should().Contain("System.Exception");
    }

    [Fact]
    public async Task GetLogEntriesAsync_ParsesMultipleEntriesFromOneFile()
    {
        var now = DateTimeOffset.UtcNow;
        WriteLogFile($"log-{now:yyyyMMdd}.txt",
            EntryLine(now, "ERR", "First error"),
            EntryLine(now.AddSeconds(1), "WRN", "Second warning"),
            EntryLine(now.AddSeconds(2), "ERR", "Third error"));

        var result = await _sut.GetLogEntriesAsync(0, 25);

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(3);
    }

    [Fact]
    public async Task GetLogEntriesAsync_FiltersByLevel()
    {
        var now = DateTimeOffset.UtcNow;
        WriteLogFile($"log-{now:yyyyMMdd}.txt",
            EntryLine(now, "ERR", "Error message"),
            EntryLine(now.AddSeconds(1), "WRN", "Warning message"));

        var result = await _sut.GetLogEntriesAsync(0, 25, level: "ERR");

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].Level.Should().Be("ERR");
    }

    [Fact]
    public async Task GetLogEntriesAsync_FiltersBySearchTerm()
    {
        var now = DateTimeOffset.UtcNow;
        WriteLogFile($"log-{now:yyyyMMdd}.txt",
            EntryLine(now, "ERR", "Database connection failed"),
            EntryLine(now.AddSeconds(1), "WRN", "Timeout warning"));

        var result = await _sut.GetLogEntriesAsync(0, 25, searchTerm: "Database");

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].Message.Should().Contain("Database");
    }

    [Fact]
    public async Task GetLogEntriesAsync_SearchTermMatchesException()
    {
        var now = DateTimeOffset.UtcNow;
        WriteLogFile($"log-{now:yyyyMMdd}.txt",
            EntryLine(now, "ERR", "Unhandled error"),
            "System.NullReferenceException: Object not set");

        var result = await _sut.GetLogEntriesAsync(0, 25, searchTerm: "NullReference");

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetLogEntriesAsync_ExcludesFilesOlderThan3Months()
    {
        var old = DateTimeOffset.UtcNow.AddMonths(-4);
        WriteLogFile($"log-{old:yyyyMMdd}.txt",
            EntryLine(old, "ERR", "Old error message"));

        var result = await _sut.GetLogEntriesAsync(0, 25);

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task GetLogEntriesAsync_SupportsPagination()
    {
        var now = DateTimeOffset.UtcNow;
        var lines = Enumerable.Range(1, 10)
            .Select(i => EntryLine(now.AddSeconds(i), "ERR", $"Message {i}"))
            .ToArray();
        WriteLogFile($"log-{now:yyyyMMdd}.txt", lines);

        var page1 = await _sut.GetLogEntriesAsync(0, 5);
        var page2 = await _sut.GetLogEntriesAsync(1, 5);

        page1.Data!.Items.Should().HaveCount(5);
        page2.Data!.Items.Should().HaveCount(5);
        page1.Data.TotalCount.Should().Be(10);
        page1.Data.Items.Should().NotIntersectWith(page2.Data!.Items);
    }

    [Fact]
    public async Task GetLogEntriesAsync_DefaultSortIsNewestFirst()
    {
        var now = DateTimeOffset.UtcNow;
        WriteLogFile($"log-{now:yyyyMMdd}.txt",
            EntryLine(now, "ERR", "First"),
            EntryLine(now.AddSeconds(1), "ERR", "Second"),
            EntryLine(now.AddSeconds(2), "ERR", "Third"));

        var result = await _sut.GetLogEntriesAsync(0, 25, sortDescending: true);

        result.Data!.Items[0].Message.Should().Be("Third");
        result.Data.Items[2].Message.Should().Be("First");
    }

    [Fact]
    public async Task GetLogEntriesAsync_MissingDirectory_ReturnsEmpty()
    {
        Directory.Delete(_logsDir, recursive: true);

        var result = await _sut.GetLogEntriesAsync(0, 25);

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().BeEmpty();
    }
}
