using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Domain.Entities.Posts;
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

    [Fact]
    public async Task Remove_OnEntityWithOwnedType_PreservesOwnedPropertyValues()
    {
        // Post is a SoftDeletableEntity that also has an OwnsOne owned type (Seo).
        // Removing it cascades the owned Seo navigation's tracked state to Deleted too;
        // the soft-delete interceptor only knows about ISoftDeletableEntity entries, so
        // without a fix the owned entry stays Deleted while the owner flips to Modified —
        // an inconsistent combination that causes EF to write nulls for the owned columns.
        var post = new Post
        {
            Title = "Doomed Post",
            SeoUrl = "doomed-post",
            Author = "Ana",
            Language = "es",
            Seo = new SeoMetadata
            {
                MetaTitle = "a",
                MetaDescription = "b",
                MetaKeywords = "c",
                CanonicalUrl = "d",
                OgImageUrl = "e"
            }
        };
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();

        _db.Posts.Remove(post);
        await _db.SaveChangesAsync();

        var found = await _db.Posts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == post.Id);

        found.Should().NotBeNull();
        found!.IsDeleted.Should().BeTrue();
        found.Seo.MetaTitle.Should().Be("a");
        found.Seo.MetaDescription.Should().Be("b");
        found.Seo.MetaKeywords.Should().Be("c");
        found.Seo.CanonicalUrl.Should().Be("d");
        found.Seo.OgImageUrl.Should().Be("e");
    }

    [Fact]
    public async Task Remove_ItemCategory_HidesItsItemsToo()
    {
        // Regression test for the combined query filter on Item: a non-nullable FK to a
        // soft-deletable ItemCategory means Item needs BOTH !IsDeleted (its own) AND
        // !Category.IsDeleted, or a soft-deleted category leaves its items still visible.
        var category = new ItemCategory { Name = "Temp Category" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        var currency = new Currency { Name = "US Dollar", ISO = "USD", IsEnabled = true };
        _db.Currencies.Add(currency);
        await _db.SaveChangesAsync();

        var item = new Item { Name = "Temp Item", CurrencyId = currency.Id, CategoryId = category.Id, Price = 1m };
        _db.Items.Add(item);
        await _db.SaveChangesAsync();

        // EF Core's change tracker performs automatic relationship fixup between tracked
        // entities sharing the same context: since `item` remains tracked here and its FK
        // matches `category`, removing `category` while `item` is still attached trips
        // EF's "required relationship severed" client-side check (the FK is non-nullable
        // and OnDelete is Restrict, so EF refuses to leave an orphaned tracked dependent).
        // In production this never happens because each service call gets a fresh
        // DbContext from IDbContextFactory, so unrelated entities are never cross-tracked.
        // Clear the tracker here to match that same isolation and exercise only what this
        // test cares about: the combined query filter behavior after a soft delete.
        _db.ChangeTracker.Clear();

        _db.ItemCategories.Remove(category);
        await _db.SaveChangesAsync();

        var visible = await _db.Items.AsNoTracking().FirstOrDefaultAsync(x => x.Id == item.Id);
        visible.Should().BeNull();

        var viaIgnoreFilters = await _db.Items.AsNoTracking().IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == item.Id);
        viaIgnoreFilters.Should().NotBeNull();
    }
}
