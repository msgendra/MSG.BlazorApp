using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class LanguageServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly LanguageService _sut;
    private readonly Mock<ICurrentUserService> _currentUser;

    public LanguageServiceTests()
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
        _sut = new LanguageService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, NullLogger<LanguageService>.Instance);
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

    private async Task SeedAsync(params Language[] languages)
    {
        _db.Languages.AddRange(languages);
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task GetPagedAsync_ReturnsPaged()
    {
        await SeedAsync(
            new Language { Name = "English", Code = "en" },
            new Language { Name = "Español", Code = "es" },
            new Language { Name = "Italiano", Code = "it" });

        var result = await _sut.GetPagedAsync(new PagedLanguageRequest { Page = 0, PageSize = 2, SortLabel = "Name" });

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(3);
        result.Data.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetPagedAsync_SearchesByNameAndCode()
    {
        await SeedAsync(
            new Language { Name = "English", Code = "en" },
            new Language { Name = "Español", Code = "es" });

        var result = await _sut.GetPagedAsync(new PagedLanguageRequest { Page = 0, PageSize = 25, Search = "en" });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Code == "en");
    }

    [Fact]
    public async Task GetEnabledAsync_ReturnsOnlyEnabled()
    {
        await SeedAsync(
            new Language { Name = "English", Code = "en", IsEnabled = true },
            new Language { Name = "Disabled", Code = "dis", IsEnabled = false });

        var result = await _sut.GetEnabledAsync();

        result.Success.Should().BeTrue();
        result.Data!.Should().HaveCount(1);
        result.Data![0].Code.Should().Be("en");
    }

    [Fact]
    public async Task CreateAsync_LowercasesCode()
    {
        var result = await _sut.CreateAsync(new CreateLanguageRequest { Name = "Français", Code = "FR" });

        result.Success.Should().BeTrue();
        result.Data!.Code.Should().Be("fr");
        var saved = await _db.Languages.FirstOrDefaultAsync(x => x.Code == "fr");
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task DeleteAsync_Succeeds()
    {
        var language = new Language { Name = "Unused", Code = "un", IsEnabled = true };
        await SeedAsync(language);

        var result = await _sut.DeleteAsync(language.Id);

        result.Success.Should().BeTrue();
        var deleted = await _db.Languages.AsNoTracking().FirstOrDefaultAsync(x => x.Id == language.Id);
        deleted.Should().BeNull();
    }

    [Fact]
    public async Task NameExistsAsync_ReturnsTrueForDuplicate()
    {
        await SeedAsync(new Language { Name = "English", Code = "en" });

        var exists = await _sut.NameExistsAsync("english");

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task NameExistsAsync_ExcludesSelf()
    {
        var language = new Language { Name = "English", Code = "en" };
        await SeedAsync(language);

        var exists = await _sut.NameExistsAsync("English", language.Id);

        exists.Should().BeFalse();
    }

    [Fact]
    public async Task CodeExistsAsync_ReturnsTrueForDuplicate()
    {
        await SeedAsync(new Language { Name = "English", Code = "en" });

        var exists = await _sut.CodeExistsAsync("EN");

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task CodeExistsAsync_ExcludesSelf()
    {
        var language = new Language { Name = "English", Code = "en" };
        await SeedAsync(language);

        var exists = await _sut.CodeExistsAsync("en", language.Id);

        exists.Should().BeFalse();
    }
}
