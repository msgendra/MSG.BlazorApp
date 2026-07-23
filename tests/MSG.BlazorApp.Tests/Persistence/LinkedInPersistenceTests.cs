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
    public async Task LinkedInConnection_ConnectionType_IsUniquePerType()
    {
        // Insert first connection of type Organization
        _db.LinkedInConnections.Add(new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Organization,
            AuthorUrn = "urn:li:organization:1",
            DisplayName = "Org One",
            AccessTokenProtected = "token1",
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(60),
            Scopes = "w_organization_social"
        });
        await _db.SaveChangesAsync();

        // Attempt to insert second connection with same ConnectionType (should violate unique constraint)
        _db.LinkedInConnections.Add(new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Organization,
            AuthorUrn = "urn:li:organization:2",
            DisplayName = "Org Two",
            AccessTokenProtected = "token2",
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(60),
            Scopes = "w_organization_social"
        });

        // Should throw because ConnectionType must be unique
        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
    }
}
