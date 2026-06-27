using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Persistence;

public class SoftDeleteTests : IDisposable
{
    private readonly AppDbContext _db;

    public SoftDeleteTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Remove_SetsIsDeletedInsteadOfHardDelete()
    {
        var category = new ItemCategory { Name = "Electronics" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(category);
        await _db.SaveChangesAsync();

        var found = await _db.ItemCategories
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == category.Id);

        found.Should().NotBeNull();
        found!.IsDeleted.Should().BeTrue();
        found.DeletedAt.Should().NotBeNull();
        found.DeletedBy.Should().Be("test-user");
    }

    [Fact]
    public async Task QueryFilter_ExcludesSoftDeletedRows()
    {
        var active = new ItemCategory { Name = "Active" };
        var toDelete = new ItemCategory { Name = "Gone" };
        _db.ItemCategories.AddRange(active, toDelete);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(toDelete);
        await _db.SaveChangesAsync();

        var results = await _db.ItemCategories.AsNoTracking().ToListAsync();

        results.Should().HaveCount(1);
        results[0].Name.Should().Be("Active");
    }

    [Fact]
    public async Task IgnoreQueryFilters_IncludesSoftDeletedRows()
    {
        var active = new ItemCategory { Name = "Active" };
        var toDelete = new ItemCategory { Name = "Gone" };
        _db.ItemCategories.AddRange(active, toDelete);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(toDelete);
        await _db.SaveChangesAsync();

        var all = await _db.ItemCategories.IgnoreQueryFilters().AsNoTracking().ToListAsync();

        all.Should().HaveCount(2);
    }

    [Fact]
    public async Task SoftDelete_CreatesAuditLogWithSoftDeleteAction()
    {
        var category = new ItemCategory { Name = "ToAudit" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(category);
        await _db.SaveChangesAsync();

        var softDeleteLog = await _db.AuditLogs
            .Where(a => a.Action == AuditAction.SoftDelete)
            .FirstOrDefaultAsync();

        softDeleteLog.Should().NotBeNull();
        softDeleteLog!.TableName.Should().Be("ItemCategories");
        softDeleteLog.EntityId.Should().Be(category.Id.ToString());
        softDeleteLog.OldValues.Should().NotBeNull();
        softDeleteLog.NewValues.Should().BeNull();
    }

    [Fact]
    public async Task SoftDelete_AuditLogOldValues_ContainsEntityData_NotSoftDeleteFields()
    {
        var category = new ItemCategory { Name = "Doomed", Description = "Will be deleted" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(category);
        await _db.SaveChangesAsync();

        var softDeleteLog = await _db.AuditLogs
            .Where(a => a.Action == AuditAction.SoftDelete)
            .FirstOrDefaultAsync();

        softDeleteLog.Should().NotBeNull();
        softDeleteLog!.OldValues.Should().Contain("Name");
        softDeleteLog.OldValues.Should().NotContain("IsDeleted");
        softDeleteLog.OldValues.Should().NotContain("DeletedAt");
        softDeleteLog.OldValues.Should().NotContain("DeletedBy");
        softDeleteLog.NewValues.Should().BeNull();
    }
}
