using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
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

public class ItemMultimediaServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ItemMultimediaService _sut;
    private int _itemId;

    public ItemMultimediaServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");
        currentUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);

        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());

        _sut = new ItemMultimediaService(new TestDbContextFactory(options, currentUser.Object), env.Object, NullLogger<ItemMultimediaService>.Instance);

        SeedItemAsync(currentUser.Object).GetAwaiter().GetResult();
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

    private async Task SeedItemAsync(ICurrentUserService currentUser)
    {
        var currency = new Currency { Name = "USD", ISO = "USD", IsEnabled = true };
        var category = new ItemCategory { Name = "Cat" };
        _db.Currencies.Add(currency);
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        var item = new Item { Name = "Test Item", CurrencyId = currency.Id, CategoryId = category.Id, Price = 1m };
        _db.Items.Add(item);
        await _db.SaveChangesAsync();
        _itemId = item.Id;
    }

    private ItemMultimedia MakeMedia(int order = 0, bool isPrimary = false) =>
        new()
        {
            ItemId = _itemId,
            Name = $"Media{order}",
            FileUrl = $"/uploads/Items/file{order}.jpg",
            MediaType = MediaType.Image,
            DisplayOrder = order,
            IsPrimary = isPrimary
        };

    [Fact]
    public async Task SaveFileAsync_AllowedImageExtension_Succeeds()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await _sut.SaveFileAsync(stream, "photo.jpg");

        result.Success.Should().BeTrue();
        result.Data.Should().StartWith("/uploads/Items/");
    }

    [Fact]
    public async Task SaveFileAsync_DisallowedExtension_Fails()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await _sut.SaveFileAsync(stream, "payload.html");

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task AddAsync_PersistsRecord()
    {
        var result = await _sut.AddAsync(new AddItemMultimediaRequest
        {
            ItemId = _itemId,
            Name = "Photo",
            FileUrl = "/uploads/Items/photo.jpg",
            MediaType = MediaType.Image,
            DisplayOrder = 0,
            IsPrimary = true
        });

        result.Success.Should().BeTrue();
        result.Data!.Name.Should().Be("Photo");
        var saved = await _db.ItemMultimedia.FirstOrDefaultAsync(x => x.Name == "Photo");
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task SetPrimaryAsync_ClearsOthersAndSetsTarget()
    {
        var m1 = MakeMedia(0, isPrimary: true);
        var m2 = MakeMedia(1, isPrimary: false);
        _db.ItemMultimedia.AddRange(m1, m2);
        await _db.SaveChangesAsync();

        var result = await _sut.SetPrimaryAsync(m2.Id, _itemId);

        result.Success.Should().BeTrue();
        var updated = await _db.ItemMultimedia.AsNoTracking().Where(x => x.ItemId == _itemId).ToListAsync();
        updated.Single(x => x.Id == m1.Id).IsPrimary.Should().BeFalse();
        updated.Single(x => x.Id == m2.Id).IsPrimary.Should().BeTrue();
    }

    [Fact]
    public async Task ReorderAsync_RenumbersDisplayOrder()
    {
        var m1 = MakeMedia(0);
        var m2 = MakeMedia(1);
        var m3 = MakeMedia(2);
        _db.ItemMultimedia.AddRange(m1, m2, m3);
        await _db.SaveChangesAsync();

        var newOrder = new[] { (m3.Id, 0), (m1.Id, 1), (m2.Id, 2) };
        var result = await _sut.ReorderAsync(_itemId, newOrder);

        result.Success.Should().BeTrue();
        var reordered = await _db.ItemMultimedia.AsNoTracking().Where(x => x.ItemId == _itemId).ToListAsync();
        reordered.Single(x => x.Id == m3.Id).DisplayOrder.Should().Be(0);
        reordered.Single(x => x.Id == m1.Id).DisplayOrder.Should().Be(1);
        reordered.Single(x => x.Id == m2.Id).DisplayOrder.Should().Be(2);
    }

    [Fact]
    public async Task DeleteAsync_RemovesRecord()
    {
        var media = MakeMedia(0);
        _db.ItemMultimedia.Add(media);
        await _db.SaveChangesAsync();

        var result = await _sut.DeleteAsync(media.Id);

        result.Success.Should().BeTrue();
        var deleted = await _db.ItemMultimedia.AsNoTracking().FirstOrDefaultAsync(x => x.Id == media.Id);
        deleted.Should().BeNull();
    }

    [Fact]
    public async Task UpdateAsync_MutatesRecord()
    {
        var media = MakeMedia(0);
        _db.ItemMultimedia.Add(media);
        await _db.SaveChangesAsync();

        var result = await _sut.UpdateAsync(new UpdateItemMultimediaRequest
        {
            Id = media.Id,
            Name = "Renamed",
            MediaType = MediaType.Video,
            DisplayOrder = 5,
            IsPrimary = true
        });

        result.Success.Should().BeTrue();
        var updated = await _db.ItemMultimedia.AsNoTracking().FirstAsync(x => x.Id == media.Id);
        updated.Name.Should().Be("Renamed");
        updated.MediaType.Should().Be(MediaType.Video);
        updated.DisplayOrder.Should().Be(5);
        updated.IsPrimary.Should().BeTrue();
    }
}
