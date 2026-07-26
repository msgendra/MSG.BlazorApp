using FluentAssertions;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Domain.Enums;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class ItemServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ItemService _sut;
    private readonly Mock<ICurrentUserService> _currentUser;
    private readonly Mock<IOutputCacheStore> _cacheStore = new();
    private int _currencyId;
    private int _categoryId;

    public ItemServiceTests()
    {
        _currentUser = new Mock<ICurrentUserService>();
        _currentUser.Setup(s => s.UserId).Returns("test-user-id");
        _currentUser.Setup(s => s.IsAdmin).Returns(false);
        _currentUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, _currentUser.Object);
        _sut = new ItemService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, _cacheStore.Object, NullLogger<ItemService>.Instance);

        SeedReferencesAsync().GetAwaiter().GetResult();
    }

    public void Dispose() => _db.Dispose();

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }

    private async Task SeedReferencesAsync()
    {
        var currency = new Currency { Name = "USD", ISO = "USD", IsEnabled = true };
        var category = new ItemCategory { Name = "Electronics" };
        _db.Currencies.Add(currency);
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();
        _currencyId = currency.Id;
        _categoryId = category.Id;
    }

    private async Task SeedItemAsync(params Item[] items)
    {
        _db.Items.AddRange(items);
        await _db.SaveChangesAsync();
    }

    private Item MakeItem(string name) =>
        new() { Name = name, CurrencyId = _currencyId, CategoryId = _categoryId, Price = 9.99m };

    [Fact]
    public async Task GetPagedAsync_ReturnsPaged()
    {
        await SeedItemAsync(MakeItem("Alpha"), MakeItem("Beta"), MakeItem("Gamma"));

        var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 2 });

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(3);
        result.Data.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetPagedAsync_FiltersByName()
    {
        await SeedItemAsync(MakeItem("Widget Pro"), MakeItem("Other"));

        var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 25, Search = "widget" });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Name == "Widget Pro");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsDto()
    {
        var item = MakeItem("My Item");
        await SeedItemAsync(item);

        var result = await _sut.GetByIdAsync(item.Id);

        result.Success.Should().BeTrue();
        result.Data!.Name.Should().Be("My Item");
        result.Data.CurrencyISO.Should().Be("USD");
    }

    [Fact]
    public async Task GetByIdAsync_NotFound_ReturnsFail()
    {
        var result = await _sut.GetByIdAsync(9999);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_PersistsEntity()
    {
        var request = new CreateItemRequest
        {
            Name = "New Item",
            CurrencyId = _currencyId,
            CategoryId = _categoryId,
            Price = 19.99m
        };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.Name.Should().Be("New Item");
        var saved = await _db.Items.FirstOrDefaultAsync(x => x.Name == "New Item");
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task UpdateAsync_MutatesEntity()
    {
        var item = MakeItem("Original");
        await SeedItemAsync(item);

        var result = await _sut.UpdateAsync(new UpdateItemRequest
        {
            Id = item.Id,
            Name = "Updated",
            CurrencyId = _currencyId,
            CategoryId = _categoryId,
            Price = 29.99m
        });

        result.Success.Should().BeTrue();
        var updated = await _db.Items.AsNoTracking().FirstAsync(x => x.Id == item.Id);
        updated.Name.Should().Be("Updated");
        updated.Price.Should().Be(29.99m);
    }

    [Fact]
    public async Task DeleteAsync_SoftDeletes()
    {
        var item = MakeItem("ToDelete");
        await SeedItemAsync(item);

        var result = await _sut.DeleteAsync(item.Id);

        result.Success.Should().BeTrue();
        var deleted = await _db.Items
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == item.Id);
        deleted.Should().NotBeNull();
        deleted!.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task NameExistsAsync_ReturnsTrueForDuplicate()
    {
        await SeedItemAsync(MakeItem("Duplicate Name"));

        var exists = await _sut.NameExistsAsync("duplicate name");

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task NameExistsAsync_ExcludesSelf()
    {
        var item = MakeItem("Unique");
        await SeedItemAsync(item);

        var exists = await _sut.NameExistsAsync("Unique", item.Id);

        exists.Should().BeFalse();
    }

    [Fact]
    public async Task GetByIdAsync_ProjectsCoverImageFromPrimary()
    {
        var item = MakeItem("Img Item");
        await SeedItemAsync(item);
        _db.ItemMultimedia.AddRange(
            new ItemMultimedia { ItemId = item.Id, Name = "A", FileUrl = "/uploads/Items/a.jpg", MediaType = MediaType.Image, DisplayOrder = 1, IsPrimary = false },
            new ItemMultimedia { ItemId = item.Id, Name = "B", FileUrl = "/uploads/Items/b.jpg", MediaType = MediaType.Image, DisplayOrder = 0, IsPrimary = true });
        await _db.SaveChangesAsync();

        var result = await _sut.GetByIdAsync(item.Id);

        result.Data!.CoverImageUrl.Should().Be("/uploads/Items/b.jpg");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnly_ExcludesInactiveItems()
    {
        await SeedItemAsync(
            MakeItem("Active Item"),
            new Item { Name = "Inactive Item", CurrencyId = _currencyId, CategoryId = _categoryId, Price = 9.99m, IsActive = false });

        var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 25, ActiveOnly = true });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Name == "Active Item");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnly_ExcludesItemsWhoseCategoryIsInactive()
    {
        var inactiveCategory = new ItemCategory { Name = "Discontinued", IsActive = false };
        _db.ItemCategories.Add(inactiveCategory);
        await _db.SaveChangesAsync();

        await SeedItemAsync(
            MakeItem("In Active Category"),
            new Item { Name = "In Inactive Category", CurrencyId = _currencyId, CategoryId = inactiveCategory.Id, Price = 9.99m });

        var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 25, ActiveOnly = true });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Name == "In Active Category");
    }

    [Fact]
    public async Task GetPagedAsync_FiltersByCategoryId()
    {
        var otherCategory = new ItemCategory { Name = "Other Category" };
        _db.ItemCategories.Add(otherCategory);
        await _db.SaveChangesAsync();

        await SeedItemAsync(
            MakeItem("In Target Category"),
            new Item { Name = "In Other Category", CurrencyId = _currencyId, CategoryId = otherCategory.Id, Price = 9.99m });

        var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 25, CategoryId = _categoryId });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items.Should().ContainSingle(x => x.Name == "In Target Category");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnlyFalse_StillIncludesInactiveItems()
    {
        await SeedItemAsync(new Item { Name = "Inactive Item", CurrencyId = _currencyId, CategoryId = _categoryId, Price = 9.99m, IsActive = false });

        var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 25 });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Name == "Inactive Item");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsIsCurrentlyActive()
    {
        var item = MakeItem("My Item");
        await SeedItemAsync(item);

        var result = await _sut.GetByIdAsync(item.Id);

        result.Data!.IsActive.Should().BeTrue();
        result.Data.IsCurrentlyActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetByIdAsync_IsCurrentlyActiveFalse_WhenCategoryInactive()
    {
        var inactiveCategory = new ItemCategory { Name = "Discontinued", IsActive = false };
        _db.ItemCategories.Add(inactiveCategory);
        await _db.SaveChangesAsync();
        var item = new Item { Name = "Orphaned", CurrencyId = _currencyId, CategoryId = inactiveCategory.Id, Price = 9.99m };
        await SeedItemAsync(item);

        var result = await _sut.GetByIdAsync(item.Id);

        result.Data!.IsActive.Should().BeTrue();
        result.Data.IsCurrentlyActive.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_EvictsItemsCacheTag()
    {
        var request = new CreateItemRequest { Name = "Cache Evict Item", CurrencyId = _currencyId, CategoryId = _categoryId, Price = 9.99m };

        await _sut.CreateAsync(request);

        _cacheStore.Verify(c => c.EvictByTagAsync("public-content", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_EvictsItemsCacheTag()
    {
        var item = MakeItem("To Update");
        await SeedItemAsync(item);

        await _sut.UpdateAsync(new UpdateItemRequest { Id = item.Id, Name = "Updated", CurrencyId = _currencyId, CategoryId = _categoryId, Price = 9.99m });

        _cacheStore.Verify(c => c.EvictByTagAsync("public-content", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_EvictsItemsCacheTag()
    {
        var item = MakeItem("To Delete");
        await SeedItemAsync(item);

        await _sut.DeleteAsync(item.Id);

        _cacheStore.Verify(c => c.EvictByTagAsync("public-content", It.IsAny<CancellationToken>()), Times.Once);
    }
}
