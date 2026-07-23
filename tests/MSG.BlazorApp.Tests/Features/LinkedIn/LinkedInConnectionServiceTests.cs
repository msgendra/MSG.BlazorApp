using System.Security.Cryptography;
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class LinkedInConnectionServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly Mock<ILinkedInApiClient> _apiClient;
    private readonly Mock<ILinkedInCredentialService> _credentialService;
    private readonly IDataProtectionProvider _dataProtectionProvider = new EphemeralDataProtectionProvider();
    private readonly LinkedInConnectionService _sut;

    public LinkedInConnectionServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);
        _apiClient = new Mock<ILinkedInApiClient>();
        _apiClient.Setup(c => c.BuildAuthorizeUrl(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns((string clientId, string scope, string redirectUri, string state) =>
                $"https://www.linkedin.com/oauth/v2/authorization?response_type=code&client_id={Uri.EscapeDataString(clientId)}&redirect_uri={Uri.EscapeDataString(redirectUri)}&scope={Uri.EscapeDataString(scope)}&state={Uri.EscapeDataString(state)}");

        _credentialService = new Mock<ILinkedInCredentialService>();
        _credentialService.Setup(s => s.GetSecretsAsync(It.IsAny<LinkedInConnectionType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInCredentialSecrets>.Ok(new LinkedInCredentialSecrets("client-id", "client-secret")));

        var settings = Options.Create(new LinkedInSettings
        {
            RedirectUri = "https://localhost:5001/linkedin/callback",
            ApiVersion = "202507"
        });

        _sut = new LinkedInConnectionService(
            new TestDbContextFactory(options, currentUser.Object),
            _apiClient.Object,
            _credentialService.Object,
            settings,
            _dataProtectionProvider,
            NullLogger<LinkedInConnectionService>.Instance);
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
    public async Task HandleCallbackAsync_PersonalConnection_CreatesConnectionWithEncryptedTokens()
    {
        var authorizeResult = await _sut.BuildAuthorizeUrlAsync(LinkedInConnectionType.Personal, null);
        var stateValue = new Uri(authorizeResult.Data!).Query.Split("state=")[1].Split('&')[0];
        var decodedState = Uri.UnescapeDataString(stateValue);

        _apiClient.Setup(c => c.ExchangeCodeAsync(It.IsAny<string>(), It.IsAny<string>(), "auth-code", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkedInTokenResult("access-token", DateTimeOffset.UtcNow.AddDays(60), "refresh-token", DateTimeOffset.UtcNow.AddDays(365), "openid profile w_member_social"));
        _apiClient.Setup(c => c.GetUserInfoAsync("access-token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkedInUserInfo("abc123", "Test Member"));

        var result = await _sut.HandleCallbackAsync("auth-code", decodedState);

        result.Success.Should().BeTrue();
        var saved = await _db.LinkedInConnections.AsNoTracking().FirstAsync();
        saved.AuthorUrn.Should().Be("urn:li:person:abc123");
        saved.DisplayName.Should().Be("Test Member");
        saved.AccessTokenProtected.Should().NotBe("access-token");
        saved.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task HandleCallbackAsync_InvalidState_ReturnsFailure()
    {
        var result = await _sut.HandleCallbackAsync("auth-code", "not-a-valid-protected-state");

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GetActiveCredentialsAsync_InactiveConnection_ReturnsFailure()
    {
        _db.LinkedInConnections.Add(new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Personal,
            AuthorUrn = "urn:li:person:abc123",
            DisplayName = "Test Member",
            AccessTokenProtected = "irrelevant",
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(60),
            Scopes = "openid profile w_member_social",
            IsActive = false
        });
        await _db.SaveChangesAsync();
        var connectionId = await _db.LinkedInConnections.Select(c => c.Id).FirstAsync();

        var result = await _sut.GetActiveCredentialsAsync(connectionId);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task DisconnectAsync_SetsIsActiveFalse_WithoutDeletingRow()
    {
        _db.LinkedInConnections.Add(new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Organization,
            AuthorUrn = "urn:li:organization:1",
            DisplayName = "Org One",
            AccessTokenProtected = "irrelevant",
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(60),
            Scopes = "w_organization_social"
        });
        await _db.SaveChangesAsync();
        var connectionId = await _db.LinkedInConnections.Select(c => c.Id).FirstAsync();

        var result = await _sut.DisconnectAsync(connectionId);

        result.Success.Should().BeTrue();
        var saved = await _db.LinkedInConnections.AsNoTracking().FirstAsync(c => c.Id == connectionId);
        saved.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task RefreshExpiringConnectionsAsync_NoRefreshToken_MarksInactive()
    {
        _db.LinkedInConnections.Add(new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Personal,
            AuthorUrn = "urn:li:person:abc123",
            DisplayName = "Test Member",
            AccessTokenProtected = "irrelevant",
            RefreshTokenProtected = null,
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(2),
            Scopes = "openid profile w_member_social"
        });
        await _db.SaveChangesAsync();

        await _sut.RefreshExpiringConnectionsAsync();

        var saved = await _db.LinkedInConnections.AsNoTracking().FirstAsync();
        saved.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task RefreshExpiringConnectionsAsync_ApiClientThrows_MarksInactive()
    {
        var protector = _dataProtectionProvider.CreateProtector("MSG.BlazorApp.LinkedIn.Tokens");
        _db.LinkedInConnections.Add(new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Personal,
            AuthorUrn = "urn:li:person:abc123",
            DisplayName = "Test Member",
            AccessTokenProtected = "irrelevant",
            RefreshTokenProtected = protector.Protect("refresh-token"),
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(2),
            RefreshTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(300),
            Scopes = "openid profile w_member_social"
        });
        await _db.SaveChangesAsync();

        _apiClient.Setup(c => c.RefreshTokenAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new LinkedInApiException("refresh failed"));

        await _sut.RefreshExpiringConnectionsAsync();

        var saved = await _db.LinkedInConnections.AsNoTracking().FirstAsync();
        saved.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task BuildAuthorizeUrlAsync_NoCredentialsConfigured_ReturnsFailure()
    {
        _credentialService.Setup(s => s.GetSecretsAsync(LinkedInConnectionType.Personal, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInCredentialSecrets>.Fail("Configure a Client ID and Secret for this connection type first."));

        var result = await _sut.BuildAuthorizeUrlAsync(LinkedInConnectionType.Personal, null);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task HandleCallbackAsync_NoCredentialsConfigured_ReturnsFailure()
    {
        var authorizeResult = await _sut.BuildAuthorizeUrlAsync(LinkedInConnectionType.Personal, null);
        var stateValue = new Uri(authorizeResult.Data!).Query.Split("state=")[1].Split('&')[0];
        var decodedState = Uri.UnescapeDataString(stateValue);

        _credentialService.Setup(s => s.GetSecretsAsync(LinkedInConnectionType.Personal, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInCredentialSecrets>.Fail("Configure a Client ID and Secret for this connection type first."));

        var result = await _sut.HandleCallbackAsync("auth-code", decodedState);

        result.Success.Should().BeFalse();
        _apiClient.Verify(c => c.ExchangeCodeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RefreshExpiringConnectionsAsync_NoCredentialsConfigured_MarksInactive()
    {
        var protector = _dataProtectionProvider.CreateProtector("MSG.BlazorApp.LinkedIn.Tokens");
        _db.LinkedInConnections.Add(new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Personal,
            AuthorUrn = "urn:li:person:abc123",
            DisplayName = "Test Member",
            AccessTokenProtected = "irrelevant",
            RefreshTokenProtected = protector.Protect("refresh-token"),
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(2),
            RefreshTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(300),
            Scopes = "openid profile w_member_social"
        });
        await _db.SaveChangesAsync();

        _credentialService.Setup(s => s.GetSecretsAsync(LinkedInConnectionType.Personal, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInCredentialSecrets>.Fail("Configure a Client ID and Secret for this connection type first."));

        await _sut.RefreshExpiringConnectionsAsync();

        var saved = await _db.LinkedInConnections.AsNoTracking().FirstAsync();
        saved.IsActive.Should().BeFalse();
        _apiClient.Verify(c => c.RefreshTokenAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
