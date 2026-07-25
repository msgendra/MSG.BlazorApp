using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostPersistenceTests : IDisposable
{
    private readonly AppDbContext _db;

    public PostPersistenceTests()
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
    public void SeoUrl_UniqueIndex_IsFilteredToExcludeSoftDeletedRows()
    {
        // A soft-deleted post's SeoUrl must not permanently block a new post from
        // reusing that slug -- otherwise SeoUrlExistsAsync (which only checks active
        // rows, matching every other soft-delete-aware uniqueness check in this
        // codebase) disagrees with the DB constraint, and a validator-approved Create
        // fails with a raw 23505 unique-violation instead of a clean validation error.
        var entityType = _db.Model.FindEntityType(typeof(Post));
        entityType.Should().NotBeNull();

        var index = entityType!.GetIndexes()
            .FirstOrDefault(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(Post.SeoUrl));

        index.Should().NotBeNull("a unique index on SeoUrl should be configured");
        index!.IsUnique.Should().BeTrue();
        index.GetFilter().Should().NotBeNullOrEmpty(
            "the index must be partial (excluding soft-deleted rows) so a deleted post's slug can be reused");
        index.GetFilter().Should().Contain("IsDeleted");
    }
}
