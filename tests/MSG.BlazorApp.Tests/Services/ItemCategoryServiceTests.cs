using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class ItemCategoryServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ItemCategoryService _sut;
    private readonly Mock<IOutputCacheStore> _cacheStore = new();

    public ItemCategoryServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");
        currentUser.Setup(s => s.IsAdmin).Returns(false);
        currentUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);

        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());

        _sut = new ItemCategoryService(new TestDbContextFactory(options, currentUser.Object), env.Object, currentUser.Object, _cacheStore.Object, NullLogger<ItemCategoryService>.Instance);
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

    private async Task SeedAsync(params ItemCategory[] categories)
    {
        _db.ItemCategories.AddRange(categories);
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task SaveImageAsync_AllowedImageExtension_Succeeds()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await _sut.SaveImageAsync(stream, "cover.png");

        result.Success.Should().BeTrue();
        result.Data.Should().StartWith("/uploads/ItemCategories/");
    }

    [Fact]
    public async Task SaveImageAsync_DisallowedExtension_Fails()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await _sut.SaveImageAsync(stream, "payload.svg");

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GetPagedAsync_ReturnsCorrectPage()
    {
        await SeedAsync(
            new ItemCategory { Name = "A" },
            new ItemCategory { Name = "B" },
            new ItemCategory { Name = "C" },
            new ItemCategory { Name = "D" },
            new ItemCategory { Name = "E" });

        var result = await _sut.GetPagedAsync(new PagedItemCategoryRequest { Page = 0, PageSize = 2 });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(2);
        result.Data.TotalCount.Should().Be(5);
    }

    [Fact]
    public async Task GetPagedAsync_FiltersByName()
    {
        await SeedAsync(
            new ItemCategory { Name = "FooBar" },
            new ItemCategory { Name = "Baz" });

        var result = await _sut.GetPagedAsync(new PagedItemCategoryRequest { Page = 0, PageSize = 25, Search = "foo" });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].Name.Should().Be("FooBar");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsDto()
    {
        var cat = new ItemCategory { Name = "Electronics", Description = "Desc", ImageUrl = "https://img.test/e.png" };
        await SeedAsync(cat);

        var result = await _sut.GetByIdAsync(cat.Id);

        result.Success.Should().BeTrue();
        result.Data!.Name.Should().Be("Electronics");
        result.Data.Description.Should().Be("Desc");
        result.Data.ImageUrl.Should().Be("https://img.test/e.png");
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
        var request = new CreateItemCategoryRequest { Name = "Books", Description = "All books" };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        var saved = await _db.ItemCategories.FirstOrDefaultAsync(x => x.Name == "Books");
        saved.Should().NotBeNull();
        saved!.Description.Should().Be("All books");
    }

    [Fact]
    public async Task CreateAsync_ReturnsCreatedDtoWithId()
    {
        var request = new CreateItemCategoryRequest { Name = "Electronics", Description = "Gadgets" };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Id.Should().BePositive();
        result.Data.Name.Should().Be("Electronics");
        result.Data.Description.Should().Be("Gadgets");
    }

    [Fact]
    public async Task UpdateAsync_MutatesEntity()
    {
        var cat = new ItemCategory { Name = "Old Name" };
        await SeedAsync(cat);

        var result = await _sut.UpdateAsync(new UpdateItemCategoryRequest
        {
            Id = cat.Id,
            Name = "New Name",
            Description = "Updated"
        });

        result.Success.Should().BeTrue();
        var updated = await _db.ItemCategories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == cat.Id);
        updated!.Name.Should().Be("New Name");
        updated.Description.Should().Be("Updated");
    }

    [Fact]
    public async Task UpdateAsync_NotFound_ReturnsFail()
    {
        var result = await _sut.UpdateAsync(new UpdateItemCategoryRequest { Id = 9999, Name = "X" });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteAsync_SoftDeletes()
    {
        var cat = new ItemCategory { Name = "ToDelete" };
        await SeedAsync(cat);
        var id = cat.Id;

        var result = await _sut.DeleteAsync(id);

        result.Success.Should().BeTrue();
        var deleted = await _db.ItemCategories
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == id);
        deleted.Should().NotBeNull();
        deleted!.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteAsync_NotFound_ReturnsFail()
    {
        var result = await _sut.DeleteAsync(9999);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_ReturnsFail_WhenNoAddPermission()
    {
        // Arrange — override the default "allow all" setup
        var restrictedUser = new Mock<ICurrentUserService>();
        restrictedUser.Setup(s => s.UserId).Returns("restricted-user");
        restrictedUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(false);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new AppDbContext(options, restrictedUser.Object);
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());
        var sut = new ItemCategoryService(new TestDbContextFactory(options, restrictedUser.Object), env.Object, restrictedUser.Object, new Mock<IOutputCacheStore>().Object, NullLogger<ItemCategoryService>.Instance);

        var result = await sut.CreateAsync(new CreateItemCategoryRequest { Name = "X" });

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Access denied");
        db.Dispose();
    }

    [Fact]
    public async Task DeleteAsync_ReturnsFail_WhenNoDeletePermission()
    {
        var restrictedUser = new Mock<ICurrentUserService>();
        restrictedUser.Setup(s => s.UserId).Returns("restricted-user");
        restrictedUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(false);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new AppDbContext(options, restrictedUser.Object);
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());
        var sut = new ItemCategoryService(new TestDbContextFactory(options, restrictedUser.Object), env.Object, restrictedUser.Object, new Mock<IOutputCacheStore>().Object, NullLogger<ItemCategoryService>.Instance);

        var result = await sut.DeleteAsync(1);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Access denied");
        db.Dispose();
    }

    [Fact]
    public async Task CreateAsync_EvictsItemsCacheTag()
    {
        var request = new CreateItemCategoryRequest { Name = "New Category" };

        await _sut.CreateAsync(request);

        _cacheStore.Verify(c => c.EvictByTagAsync("public-content", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_EvictsItemsCacheTag()
    {
        var category = new ItemCategory { Name = "Original" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        await _sut.UpdateAsync(new UpdateItemCategoryRequest { Id = category.Id, Name = "Updated" });

        _cacheStore.Verify(c => c.EvictByTagAsync("public-content", It.IsAny<CancellationToken>()), Times.Once);
    }
}
