using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Persistence;

public class LinkedInPersistenceTests : IDisposable
{
    private readonly AppDbContext _db;

    public LinkedInPersistenceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task LinkedInConnection_And_LinkedInPost_RoundTrip()
    {
        var connection = new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Personal,
            AuthorUrn = "urn:li:person:abc123",
            DisplayName = "Test Member",
            AccessTokenProtected = "encrypted-access-token",
            RefreshTokenProtected = "encrypted-refresh-token",
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(60),
            RefreshTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(365),
            Scopes = "openid profile w_member_social"
        };
        _db.LinkedInConnections.Add(connection);
        await _db.SaveChangesAsync();

        _db.LinkedInPosts.Add(new LinkedInPost
        {
            LinkedInConnectionId = connection.Id,
            Commentary = "Hello LinkedIn",
            LinkedInPostUrn = "urn:li:share:123",
            Status = LinkedInPostStatus.Published,
            PublishedAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        var loaded = await _db.LinkedInPosts
            .AsNoTracking()
            .Include(p => p.LinkedInConnection)
            .FirstAsync();

        loaded.LinkedInConnection.DisplayName.Should().Be("Test Member");
        loaded.Status.Should().Be(LinkedInPostStatus.Published);
    }

    [Fact]
    public void LinkedInConnection_ConnectionType_HasUniqueIndexConfigured()
    {
        var entityType = _db.Model.FindEntityType(typeof(LinkedInConnection));
        entityType.Should().NotBeNull();

        var index = entityType!.GetIndexes()
            .FirstOrDefault(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(LinkedInConnection.ConnectionType));

        index.Should().NotBeNull("a unique index on ConnectionType should be configured so only one connection per type can exist");
        index!.IsUnique.Should().BeTrue();
    }

    [Fact]
    public async Task LinkedInCredential_RoundTrip_And_UniqueIndexConfigured()
    {
        _db.LinkedInCredentials.Add(new LinkedInCredential
        {
            ConnectionType = LinkedInConnectionType.Personal,
            ClientId = "client-id-value",
            ClientSecretProtected = "encrypted-secret-value"
        });
        await _db.SaveChangesAsync();

        var loaded = await _db.LinkedInCredentials.AsNoTracking().FirstAsync();
        loaded.ClientId.Should().Be("client-id-value");
        loaded.ClientSecretProtected.Should().Be("encrypted-secret-value");

        var entityType = _db.Model.FindEntityType(typeof(LinkedInCredential));
        entityType.Should().NotBeNull();
        var index = entityType!.GetIndexes()
            .FirstOrDefault(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(LinkedInCredential.ConnectionType));
        index.Should().NotBeNull("a unique index on ConnectionType should be configured so only one credential set per type can exist");
        index!.IsUnique.Should().BeTrue();
    }
}
