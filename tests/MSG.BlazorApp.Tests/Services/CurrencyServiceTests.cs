using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class CurrencyServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly CurrencyService _sut;
    private readonly Mock<ICurrentUserService> _currentUser;

    public CurrencyServiceTests()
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
        _sut = new CurrencyService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, NullLogger<CurrencyService>.Instance);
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

    private async Task SeedAsync(params Currency[] currencies)
    {
        _db.Currencies.AddRange(currencies);
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task GetPagedAsync_ReturnsPaged()
    {
        await SeedAsync(
            new Currency { Name = "US Dollar", ISO = "USD" },
            new Currency { Name = "Euro", ISO = "EUR" },
            new Currency { Name = "Argentine Peso", ISO = "ARS" });

        var result = await _sut.GetPagedAsync(new PagedCurrencyRequest { Page = 0, PageSize = 2, SortLabel = "ISO" });

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(3);
        result.Data.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetPagedAsync_SearchesByISOAndName()
    {
        await SeedAsync(
            new Currency { Name = "US Dollar", ISO = "USD" },
            new Currency { Name = "Euro", ISO = "EUR" });

        var result = await _sut.GetPagedAsync(new PagedCurrencyRequest { Page = 0, PageSize = 25, Search = "us" });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.ISO == "USD");
    }

    [Fact]
    public async Task GetEnabledAsync_ReturnsOnlyEnabled()
    {
        await SeedAsync(
            new Currency { Name = "US Dollar", ISO = "USD", IsEnabled = true },
            new Currency { Name = "Disabled", ISO = "DIS", IsEnabled = false });

        var result = await _sut.GetEnabledAsync();

        result.Success.Should().BeTrue();
        result.Data!.Should().HaveCount(1);
        result.Data![0].ISO.Should().Be("USD");
    }

    [Fact]
    public async Task CreateAsync_UppercasesISO()
    {
        var result = await _sut.CreateAsync(new CreateCurrencyRequest { Name = "British Pound", ISO = "gbp" });

        result.Success.Should().BeTrue();
        result.Data!.ISO.Should().Be("GBP");
        var saved = await _db.Currencies.FirstOrDefaultAsync(x => x.ISO == "GBP");
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task DeleteAsync_BlockedWhenReferencedByItem()
    {
        var currency = new Currency { Name = "Test", ISO = "TST", IsEnabled = true };
        _db.Currencies.Add(currency);
        var category = new ItemCategory { Name = "Cat" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        _db.Items.Add(new Item { Name = "Item1", CurrencyId = currency.Id, CategoryId = category.Id, Price = 10 });
        await _db.SaveChangesAsync();

        var result = await _sut.DeleteAsync(currency.Id);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Cannot delete currency with active items");
    }

    [Fact]
    public async Task DeleteAsync_SucceedsWhenNoItems()
    {
        var currency = new Currency { Name = "Unused", ISO = "UNU", IsEnabled = true };
        await SeedAsync(currency);

        var result = await _sut.DeleteAsync(currency.Id);

        result.Success.Should().BeTrue();
        var deleted = await _db.Currencies.AsNoTracking().FirstOrDefaultAsync(x => x.Id == currency.Id);
        deleted.Should().BeNull();
    }

    [Fact]
    public async Task IsoExistsAsync_ReturnsTrueForDuplicate()
    {
        await SeedAsync(new Currency { Name = "Euro", ISO = "EUR" });

        var exists = await _sut.IsoExistsAsync("eur");

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task IsoExistsAsync_ExcludesSelf()
    {
        var currency = new Currency { Name = "Euro", ISO = "EUR" };
        await SeedAsync(currency);

        var exists = await _sut.IsoExistsAsync("EUR", currency.Id);

        exists.Should().BeFalse();
    }
}
