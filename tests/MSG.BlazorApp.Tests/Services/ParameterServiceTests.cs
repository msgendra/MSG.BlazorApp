using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class ParameterServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ParameterService _sut;
    private readonly HybridCache _cache;

    public ParameterServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);

        var cacheServices = new ServiceCollection();
        cacheServices.AddHybridCache();
        _cache = cacheServices.BuildServiceProvider().GetRequiredService<HybridCache>();

        var dataProtectionProvider = new EphemeralDataProtectionProvider();

        _sut = new ParameterService(
            new TestDbContextFactory(options, currentUser.Object),
            _cache,
            dataProtectionProvider,
            NullLogger<ParameterService>.Instance);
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

    private static EmailSettingsDto SampleSettings() => new()
    {
        FromAddress = "noreply@test.com",
        FromName = "Test App",
        Smtp = new SmtpSettingsDto
        {
            Host = "smtp.test.com",
            Port = 587,
            UseSsl = true,
            Username = "smtp-user",
            Password = "super-secret-password"
        },
        SendGrid = new SendGridSettingsDto { ApiKey = "SG.super-secret-key" }
    };

    [Fact]
    public async Task GetEmailSettingsAsync_ReturnsDefaultEmpty_WhenNoRowExists()
    {
        var result = await _sut.GetEmailSettingsAsync();

        result.Success.Should().BeTrue();
        result.Data!.FromAddress.Should().BeEmpty();
        result.Data.Smtp.Host.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateEmailSettingsAsync_CreatesRow_OnFirstSave()
    {
        var updateResult = await _sut.UpdateEmailSettingsAsync(SampleSettings());
        updateResult.Success.Should().BeTrue();

        var getResult = await _sut.GetEmailSettingsAsync();
        getResult.Data!.FromAddress.Should().Be("noreply@test.com");
        getResult.Data.Smtp.Password.Should().Be("super-secret-password");
        getResult.Data.SendGrid.ApiKey.Should().Be("SG.super-secret-key");

        (await _db.Parameters.AsNoTracking().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task UpdateEmailSettingsAsync_EncryptsSecretsAtRest()
    {
        await _sut.UpdateEmailSettingsAsync(SampleSettings());

        var stored = await _db.Parameters.AsNoTracking().FirstAsync(p => p.GroupKey == "EmailSettings");

        stored.JsonValue.Should().NotContain("super-secret-password");
        stored.JsonValue.Should().NotContain("SG.super-secret-key");
        stored.JsonValue.Should().Contain("smtp-user"); // non-secret field stays plaintext
    }

    [Fact]
    public async Task GetEmailSettingsAsync_ReturnsCachedValue_WhenDbChangedDirectly()
    {
        await _sut.UpdateEmailSettingsAsync(SampleSettings());
        await _sut.GetEmailSettingsAsync(); // populate cache

        var row = await _db.Parameters.FirstAsync(p => p.GroupKey == "EmailSettings");
        row.JsonValue = row.JsonValue.Replace("smtp-user", "tampered-directly");
        await _db.SaveChangesAsync();

        var result = await _sut.GetEmailSettingsAsync();

        result.Data!.Smtp.Username.Should().Be("smtp-user"); // stale cached value, not the direct DB edit
    }

    [Fact]
    public async Task UpdateEmailSettingsAsync_InvalidatesCache_SoNextGetReflectsChange()
    {
        await _sut.UpdateEmailSettingsAsync(SampleSettings());
        await _sut.GetEmailSettingsAsync(); // populate cache

        var updated = SampleSettings();
        updated.Smtp.Username = "new-user";
        await _sut.UpdateEmailSettingsAsync(updated);

        var result = await _sut.GetEmailSettingsAsync();

        result.Data!.Smtp.Username.Should().Be("new-user");
    }

    [Fact]
    public async Task GetEmailSettingsAsync_TreatsUndecryptableSecretAsUnset_WhenKeyRingChanged()
    {
        // Encrypt with a DIFFERENT key ring than the one ParameterService/_sut uses,
        // simulating exactly what happens after a Data Protection key-storage change:
        // the ciphertext references a key GUID that no longer exists in the current ring.
        var otherProvider = new EphemeralDataProtectionProvider();
        var otherProtector = otherProvider.CreateProtector("MSG.BlazorApp.Parameters.EmailSettings");

        var corrupted = new EmailSettingsDto
        {
            FromAddress = "still-readable@test.com",
            FromName = "Still Readable",
            Smtp = new SmtpSettingsDto
            {
                Host = "smtp.test.com",
                Port = 587,
                UseSsl = true,
                Username = "smtp-user",
                Password = otherProtector.Protect("undecryptable-password") // wrong key ring
            },
            SendGrid = new SendGridSettingsDto { ApiKey = otherProtector.Protect("undecryptable-key") }
        };

        var json = System.Text.Json.JsonSerializer.Serialize(corrupted);
        _db.Parameters.Add(new Parameter { GroupKey = "EmailSettings", JsonValue = json });
        await _db.SaveChangesAsync();

        var result = await _sut.GetEmailSettingsAsync();

        result.Success.Should().BeTrue();
        result.Data!.FromAddress.Should().Be("still-readable@test.com"); // plaintext fields survive
        result.Data.Smtp.Host.Should().Be("smtp.test.com");
        result.Data.Smtp.Password.Should().BeEmpty(); // undecryptable secret degrades to empty, not a Fail
        result.Data.SendGrid.ApiKey.Should().BeEmpty();
    }
}
