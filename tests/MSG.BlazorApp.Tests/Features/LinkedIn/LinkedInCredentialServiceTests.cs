using System.Security.Cryptography;
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class LinkedInCredentialServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly IDataProtectionProvider _dataProtectionProvider = new EphemeralDataProtectionProvider();
    private readonly LinkedInCredentialService _sut;

    public LinkedInCredentialServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);

        _sut = new LinkedInCredentialService(
            new TestDbContextFactory(options, currentUser.Object),
            _dataProtectionProvider,
            NullLogger<LinkedInCredentialService>.Instance);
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

    [Fact]
    public async Task SaveAsync_NewType_NoSecretProvided_ReturnsFailure()
    {
        var result = await _sut.SaveAsync(LinkedInConnectionType.Personal, "client-id", newClientSecret: null);

        result.Success.Should().BeFalse();
        (await _db.LinkedInCredentials.AsNoTracking().AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task SaveAsync_NewType_WithSecret_CreatesEncryptedRow()
    {
        var result = await _sut.SaveAsync(LinkedInConnectionType.Personal, "client-id", "client-secret");

        result.Success.Should().BeTrue();
        var saved = await _db.LinkedInCredentials.AsNoTracking().FirstAsync();
        saved.ClientId.Should().Be("client-id");
        saved.ClientSecretProtected.Should().NotBe("client-secret");
    }

    [Fact]
    public async Task SaveAsync_ExistingType_BlankSecret_KeepsExistingSecretUnchanged()
    {
        await _sut.SaveAsync(LinkedInConnectionType.Personal, "client-id", "original-secret");
        var originalProtected = (await _db.LinkedInCredentials.AsNoTracking().FirstAsync()).ClientSecretProtected;

        var result = await _sut.SaveAsync(LinkedInConnectionType.Personal, "updated-client-id", newClientSecret: null);

        result.Success.Should().BeTrue();
        var saved = await _db.LinkedInCredentials.AsNoTracking().FirstAsync();
        saved.ClientId.Should().Be("updated-client-id");
        saved.ClientSecretProtected.Should().Be(originalProtected);
    }

    [Fact]
    public async Task SaveAsync_ExistingType_NewSecret_OverwritesSecret()
    {
        await _sut.SaveAsync(LinkedInConnectionType.Personal, "client-id", "original-secret");
        var originalProtected = (await _db.LinkedInCredentials.AsNoTracking().FirstAsync()).ClientSecretProtected;

        var result = await _sut.SaveAsync(LinkedInConnectionType.Personal, "client-id", "new-secret");

        result.Success.Should().BeTrue();
        var saved = await _db.LinkedInCredentials.AsNoTracking().FirstAsync();
        saved.ClientSecretProtected.Should().NotBe(originalProtected);
    }

    [Fact]
    public async Task GetAllAsync_NeverExposesSecretValue_OnlyHasClientSecretFlag()
    {
        await _sut.SaveAsync(LinkedInConnectionType.Personal, "client-id", "client-secret");

        var result = await _sut.GetAllAsync();

        result.Success.Should().BeTrue();
        result.Data.Should().ContainSingle();
        result.Data![0].ClientId.Should().Be("client-id");
        result.Data![0].HasClientSecret.Should().BeTrue();
        result.Data![0].ConnectionType.Should().Be("Personal");
    }

    [Fact]
    public async Task GetSecretsAsync_NotConfigured_ReturnsFailure()
    {
        var result = await _sut.GetSecretsAsync(LinkedInConnectionType.Organization);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GetSecretsAsync_Configured_ReturnsDecryptedValues()
    {
        await _sut.SaveAsync(LinkedInConnectionType.Organization, "client-id", "client-secret");

        var result = await _sut.GetSecretsAsync(LinkedInConnectionType.Organization);

        result.Success.Should().BeTrue();
        result.Data!.ClientId.Should().Be("client-id");
        result.Data!.ClientSecret.Should().Be("client-secret");
    }

    [Fact]
    public async Task GetSecretsAsync_UndecryptableSecret_ReturnsFailureNotException()
    {
        var otherProtector = new EphemeralDataProtectionProvider().CreateProtector("MSG.BlazorApp.LinkedIn.Tokens");
        _db.LinkedInCredentials.Add(new LinkedInCredential
        {
            ConnectionType = LinkedInConnectionType.Personal,
            ClientId = "client-id",
            ClientSecretProtected = otherProtector.Protect("client-secret")
        });
        await _db.SaveChangesAsync();

        var result = await _sut.GetSecretsAsync(LinkedInConnectionType.Personal);

        result.Success.Should().BeFalse();
    }
}
