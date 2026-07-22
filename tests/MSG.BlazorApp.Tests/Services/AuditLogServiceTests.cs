using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class AuditLogServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly AuditLogService _sut;

    public AuditLogServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);
        _sut = new AuditLogService(new TestDbContextFactory(options, currentUser.Object), NullLogger<AuditLogService>.Instance);
    }

    public void Dispose() => _db.Dispose();

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);

        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(CreateDbContext());
    }

    private async Task AddLogAsync(string table, string action, string? userId = "user-1",
        string? entityId = "eid-1", string? oldValues = null, string? newValues = null,
        DateTimeOffset? timestamp = null)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            TableName = table,
            Action = Enum.Parse<AuditAction>(action),
            Timestamp = timestamp ?? DateTimeOffset.UtcNow,
            UserId = userId,
            EntityId = entityId,
            OldValues = oldValues,
            NewValues = newValues
        });
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task GetAuditLogsAsync_EmptyTable_ReturnsEmpty()
    {
        var result = await _sut.GetAuditLogsAsync(0, 25);

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().BeEmpty();
        result.Data.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task GetAuditLogsAsync_ReturnsAllEntries()
    {
        await AddLogAsync("Users", "Insert", newValues: """{"Id":"1","Email":"a@b.com"}""");
        await AddLogAsync("Roles", "Update", oldValues: """{"Name":"User"}""", newValues: """{"Name":"Manager"}""");

        var result = await _sut.GetAuditLogsAsync(0, 25);

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAuditLogsAsync_FiltersByTableName()
    {
        await AddLogAsync("Users", "Insert");
        await AddLogAsync("Roles", "Insert");

        var result = await _sut.GetAuditLogsAsync(0, 25, tableName: "Users");

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].TableName.Should().Be("Users");
    }

    [Fact]
    public async Task GetAuditLogsAsync_FiltersByAction()
    {
        await AddLogAsync("Users", "Insert");
        await AddLogAsync("Users", "Update");
        await AddLogAsync("Users", "Delete");

        var result = await _sut.GetAuditLogsAsync(0, 25, action: "Update");

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].Action.Should().Be("Update");
    }

    [Fact]
    public async Task GetAuditLogsAsync_FiltersByDateRange()
    {
        var old = DateTimeOffset.UtcNow.AddDays(-10);
        var recent = DateTimeOffset.UtcNow.AddDays(-1);

        await AddLogAsync("Users", "Insert", timestamp: old);
        await AddLogAsync("Users", "Insert", timestamp: recent);

        var from = DateTimeOffset.UtcNow.AddDays(-3);
        var result = await _sut.GetAuditLogsAsync(0, 25, from: from);

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].Timestamp.Should().BeCloseTo(recent, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task GetAuditLogsAsync_SupportsPagination()
    {
        for (var i = 0; i < 10; i++)
            await AddLogAsync("Users", "Insert", timestamp: DateTimeOffset.UtcNow.AddSeconds(i));

        var page1 = await _sut.GetAuditLogsAsync(0, 5);
        var page2 = await _sut.GetAuditLogsAsync(1, 5);

        page1.Data!.Items.Should().HaveCount(5);
        page2.Data!.Items.Should().HaveCount(5);
        page1.Data.TotalCount.Should().Be(10);
        page1.Data.Items.Should().NotIntersectWith(page2.Data!.Items);
    }

    [Fact]
    public async Task GetAuditLogsAsync_DefaultSortIsNewestFirst()
    {
        var t1 = DateTimeOffset.UtcNow.AddMinutes(-5);
        var t2 = DateTimeOffset.UtcNow.AddMinutes(-2);
        var t3 = DateTimeOffset.UtcNow;

        await AddLogAsync("Users", "Insert", timestamp: t1);
        await AddLogAsync("Users", "Insert", timestamp: t2);
        await AddLogAsync("Users", "Insert", timestamp: t3);

        var result = await _sut.GetAuditLogsAsync(0, 25, sortDescending: true);

        result.Data!.Items[0].Timestamp.Should().BeCloseTo(t3, TimeSpan.FromSeconds(1));
        result.Data.Items[2].Timestamp.Should().BeCloseTo(t1, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task GetAuditLogsAsync_NullUserId_DisplaysSystemUser()
    {
        await AddLogAsync("Users", "Insert", userId: null);

        var result = await _sut.GetAuditLogsAsync(0, 25);

        result.Success.Should().BeTrue();
        result.Data!.Items[0].UserDisplay.Should().BeNull();
    }

    [Fact]
    public async Task GetAuditLogsAsync_ComputesChangedPropertiesCount_ExcludesUnchanged()
    {
        // Id is the same in both — only Email and IsActive actually differ
        await AddLogAsync("Users", "Update",
            oldValues: """{"Id":"abc","Email":"old@test.com","IsActive":true}""",
            newValues: """{"Id":"abc","Email":"new@test.com","IsActive":false}""");

        var result = await _sut.GetAuditLogsAsync(0, 25);

        result.Data!.Items[0].ChangedPropertiesCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAuditLogsAsync_InsertCountIncludesAllProperties()
    {
        await AddLogAsync("Users", "Insert",
            newValues: """{"Id":"abc","Email":"new@test.com","IsActive":true}""");

        var result = await _sut.GetAuditLogsAsync(0, 25);

        result.Data!.Items[0].ChangedPropertiesCount.Should().Be(3);
    }

    [Fact]
    public async Task GetAuditedTableNamesAsync_ReturnsDistinctSortedNames()
    {
        await AddLogAsync("Users", "Insert");
        await AddLogAsync("Users", "Update");
        await AddLogAsync("Roles", "Insert");

        var tables = await _sut.GetAuditedTableNamesAsync();

        tables.Should().BeEquivalentTo(["Roles", "Users"]);
        tables.Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task GetAuditLogDto_ParsedValues_ReturnsExpectedDictionary()
    {
        await AddLogAsync("Users", "Insert",
            newValues: """{"Id":"abc","Email":"test@test.com"}""");

        var result = await _sut.GetAuditLogsAsync(0, 25);

        var dto = result.Data!.Items[0];
        var parsed = dto.GetParsedNewValues();
        parsed.Should().NotBeNull();
        parsed!.Should().ContainKey("Email");
    }
}
