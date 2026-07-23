# LinkedIn Integration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let admins connect a LinkedIn Personal profile and/or Organization page, publish text/link/image posts to one or both, and see a local publish-history list — built as an isolated, removable feature module per `docs/superpowers/specs/2026-07-23-linkedin-integration-design.md`.

**Architecture:** Clean Architecture (`Domain ← Contracts ← Application ← Infrastructure ← Web`), every LinkedIn file under a `Features/LinkedIn/` folder per layer, gated by a `Features:LinkedInEnabled` config flag. LinkedIn only allows self-serve *writing* of posts (`w_member_social`/`w_organization_social`); reading them back is partner-gated, so this feature's own `LinkedInPost` table is the system of record — the LinkedIn API is called only to publish, never to list.

**Tech Stack:** .NET 10, EF Core + Npgsql, ASP.NET Core Data Protection (token encryption), Hangfire (recurring token refresh), FluentValidation, MudBlazor, xUnit + Moq + FluentAssertions.

## Global Constraints

- Layer dependency direction: `Domain ← Contracts ← Application ← Infrastructure ← Web`. Never reference an outer layer from an inner one.
- All service methods return `ServiceResult` / `ServiceResult<T>` — never throw to a UI-facing caller. Exceptions are only thrown/caught inside the Infrastructure HTTP layer (`LinkedInApiClient`) and are always caught by the service that calls it.
- Every service method that opens a `DbContext` uses `IDbContextFactory<AppDbContext>.CreateDbContextAsync(ct)`, rethrows `OperationCanceledException`, and uses `AsNoTracking()` for list/read-only queries.
- Feature isolation: every new file lives under a `Features/LinkedIn/` folder (or `Entities/LinkedIn/`, `Contracts/LinkedIn/`) with its own sub-namespace ending in `.LinkedIn`, so the whole feature can be deleted as a unit. Exactly one conditional line per shared composition file (`InfrastructureServiceExtensions`, `WebEndpointExtensions`, `RecurringJobsSetup`, `NavMenu.razor`), gated by `configuration.GetValue<bool>("Features:LinkedInEnabled")`.
- Token encryption uses the existing `IDataProtectionProvider` (already configured in `WebServiceExtensions.cs` with persisted keys) — same mechanism as `ParameterService`, not a new one.
- Permission checks use the existing `AppFeatures` / `Permission:{Feature}.{Action}` policy system. Adding `"LinkedIn"` to `AppFeatures.All` is sufficient — **no new seeding code is needed**: `PermissionService.GetPermissionClaimValuesAsync` already grants Admin every feature/action dynamically, and `SeedDataService.SeedDefaultPermissionsAsync` already loops `AppFeatures.All` for Manager/User.
- Code-behind pattern: every `.razor` with logic gets a `.razor.cs` partial class, `[Inject]` properties, no `@code` blocks.
- Localization: every user-facing string goes through `IStringLocalizer<SharedResource>`, with matching keys added to **both** `SharedResource.es.resx` and `SharedResource.en-US.resx`.
- Tests: xUnit + Moq + FluentAssertions in `tests/MSG.BlazorApp.Tests/`, unit tests only — no integration tests against a live database or a live LinkedIn API.
- Build/test commands: `dotnet build MSG.BlazorApp.slnx`, `dotnet test MSG.BlazorApp.slnx` — run and report both before any task claiming "done".
- Migration command: `dotnet ef migrations add <Name> --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`.

---

### Task 1: Domain Entities & EF Persistence Wiring

**Files:**
- Create: `src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInConnectionType.cs`
- Create: `src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInPostStatus.cs`
- Create: `src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInConnection.cs`
- Create: `src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInPost.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`
- Test: `tests/MSG.BlazorApp.Tests/Persistence/LinkedInPersistenceTests.cs`

**Interfaces:**
- Produces: `LinkedInConnectionType { Personal, Organization }`, `LinkedInPostStatus { Published, Failed }`, `LinkedInConnection` (properties: `Id, ConnectionType, AuthorUrn, DisplayName, AccessTokenProtected, RefreshTokenProtected?, AccessTokenExpiresAt, RefreshTokenExpiresAt?, Scopes, IsActive`), `LinkedInPost` (properties: `Id, LinkedInConnectionId, LinkedInConnection, Commentary, ArticleUrl?, ImagePath?, LinkedInPostUrn?, Status, ErrorMessage?, PublishedAt`). `AppDbContext.LinkedInConnections` / `AppDbContext.LinkedInPosts` `DbSet`s. All later tasks depend on these exact names.

- [ ] **Step 1: Create the enums**

`src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInConnectionType.cs`:
```csharp
namespace MSG.BlazorApp.Domain.Entities.LinkedIn;

public enum LinkedInConnectionType
{
    Personal,
    Organization
}
```

`src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInPostStatus.cs`:
```csharp
namespace MSG.BlazorApp.Domain.Entities.LinkedIn;

public enum LinkedInPostStatus
{
    Published,
    Failed
}
```

- [ ] **Step 2: Create the entities**

`src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInConnection.cs`:
```csharp
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities.LinkedIn;

public class LinkedInConnection : AuditableEntity
{
    public int Id { get; set; }
    public LinkedInConnectionType ConnectionType { get; set; }
    public string AuthorUrn { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AccessTokenProtected { get; set; } = string.Empty;
    public string? RefreshTokenProtected { get; set; }
    public DateTimeOffset AccessTokenExpiresAt { get; set; }
    public DateTimeOffset? RefreshTokenExpiresAt { get; set; }
    public string Scopes { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
```

`src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInPost.cs`:
```csharp
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities.LinkedIn;

public class LinkedInPost : AuditableEntity
{
    public int Id { get; set; }
    public int LinkedInConnectionId { get; set; }
    public LinkedInConnection LinkedInConnection { get; set; } = default!;
    public string Commentary { get; set; } = string.Empty;
    public string? ArticleUrl { get; set; }
    public string? ImagePath { get; set; }
    public string? LinkedInPostUrn { get; set; }
    public LinkedInPostStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
}
```

- [ ] **Step 3: Wire both entities into `AppDbContext`**

In `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`, add the using at the top:
```csharp
using MSG.BlazorApp.Domain.Entities.LinkedIn;
```

Add two `DbSet` properties next to the existing ones (after `public DbSet<Parameter> Parameters => Set<Parameter>();`):
```csharp
public DbSet<LinkedInConnection> LinkedInConnections => Set<LinkedInConnection>();
public DbSet<LinkedInPost> LinkedInPosts => Set<LinkedInPost>();
```

Add configuration blocks inside `OnModelCreating`, after the `Parameter` block and before the soft-delete query-filter loop:
```csharp
builder.Entity<LinkedInConnection>(e =>
{
    e.ToTable("LinkedInConnections");
    e.Property(c => c.ConnectionType).HasConversion<string>();
    e.Property(c => c.AuthorUrn).HasMaxLength(200).IsRequired();
    e.Property(c => c.DisplayName).HasMaxLength(200).IsRequired();
    e.Property(c => c.AccessTokenProtected).HasMaxLength(4000).IsRequired();
    e.Property(c => c.RefreshTokenProtected).HasMaxLength(4000);
    e.Property(c => c.Scopes).HasMaxLength(500).IsRequired();
    e.HasIndex(c => c.ConnectionType).IsUnique();
});

builder.Entity<LinkedInPost>(e =>
{
    e.ToTable("LinkedInPosts");
    e.Property(p => p.Commentary).HasMaxLength(3000).IsRequired();
    e.Property(p => p.ArticleUrl).HasMaxLength(500);
    e.Property(p => p.ImagePath).HasMaxLength(500);
    e.Property(p => p.LinkedInPostUrn).HasMaxLength(200);
    e.Property(p => p.Status).HasConversion<string>();
    e.HasOne(p => p.LinkedInConnection)
        .WithMany()
        .HasForeignKey(p => p.LinkedInConnectionId)
        .OnDelete(DeleteBehavior.Restrict);
});
```

`LinkedInConnection` has a unique index on `ConnectionType` because the design is one shared connection per type (Personal, Organization) — `HandleCallbackAsync` in Task 4 upserts by type. Neither entity implements `ISoftDeletableEntity`, so the query-filter-matching rule doesn't apply here.

- [ ] **Step 4: Write the failing persistence test**

Create `tests/MSG.BlazorApp.Tests/Persistence/LinkedInPersistenceTests.cs`:
```csharp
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

        var count = await _db.LinkedInConnections.CountAsync();
        count.Should().Be(1);
    }
}
```

- [ ] **Step 5: Run the tests to verify they fail (types don't exist yet if run before Steps 1-3, or pass if run after — run now to confirm the project builds)**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInPersistenceTests`
Expected: PASS (Steps 1-3 already created the types before this test runs; this confirms the entities and `AppDbContext` wiring are correct)

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Domain/Entities/LinkedIn src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs tests/MSG.BlazorApp.Tests/Persistence/LinkedInPersistenceTests.cs
git commit -m "feat: add LinkedIn domain entities and EF persistence wiring"
```

---

### Task 2: Contracts, AppFeatures & Application Interfaces

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInConnectionDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInPostDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/LinkedIn/CreateLinkedInPostRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/LinkedIn/PagedLinkedInPostRequest.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs`
- Create: `src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInApiClient.cs`
- Create: `src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInConnectionService.cs`
- Create: `src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInPostService.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/CreateLinkedInPostRequestValidator.cs`
- Test: `tests/MSG.BlazorApp.Tests/Validators/CreateLinkedInPostRequestValidatorTests.cs`
- Test: `tests/MSG.BlazorApp.Tests/Permissions/AppFeaturesTests.cs`

**Interfaces:**
- Consumes: `LinkedInConnectionType`, `LinkedInPostStatus` (Task 1).
- Produces: `LinkedInConnectionDto`, `LinkedInPostDto`, `CreateLinkedInPostRequest`, `PagedLinkedInPostRequest`; `ILinkedInApiClient` + records `LinkedInTokenResult`, `LinkedInUserInfo`, `LinkedInImageUploadTarget`, `LinkedInCreatePostPayload`, and `LinkedInApiException`; `ILinkedInConnectionService` + record `LinkedInConnectionCredentials`; `ILinkedInPostService`. Every later Infrastructure/Web task depends on these exact names and signatures.

- [ ] **Step 1: Create the Contracts DTOs and requests**

`src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInConnectionDto.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.LinkedIn;

public class LinkedInConnectionDto
{
    public int Id { get; init; }
    public string ConnectionType { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public DateTimeOffset AccessTokenExpiresAt { get; init; }
}
```

`src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInPostDto.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.LinkedIn;

public class LinkedInPostDto
{
    public int Id { get; init; }
    public int LinkedInConnectionId { get; init; }
    public string ConnectionDisplayName { get; init; } = string.Empty;
    public string Commentary { get; init; } = string.Empty;
    public string? ArticleUrl { get; init; }
    public string? ImagePath { get; init; }
    public string? LinkedInPostUrn { get; init; }
    public string LinkedInPostUrl { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? ErrorMessage { get; init; }
    public DateTimeOffset PublishedAt { get; init; }
}
```

`src/MSG.BlazorApp.Contracts/LinkedIn/CreateLinkedInPostRequest.cs`:
```csharp
using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.LinkedIn;

public class CreateLinkedInPostRequest
{
    [Display(Name = "LinkedIn.Composer.CommentaryLabel")]
    public string Commentary { get; set; } = string.Empty;

    [Display(Name = "LinkedIn.Composer.ArticleUrlLabel")]
    public string? ArticleUrl { get; set; }

    public List<int> ConnectionIds { get; set; } = [];
    public string? ImageFileName { get; set; }
    public byte[]? ImageBytes { get; set; }
}
```

`src/MSG.BlazorApp.Contracts/LinkedIn/PagedLinkedInPostRequest.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.LinkedIn;

public class PagedLinkedInPostRequest
{
    public int Page { get; set; }
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
}
```

- [ ] **Step 2: Add `LinkedIn` to `AppFeatures`**

In `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs`, add the constant next to the existing ones:
```csharp
public const string LinkedIn = "LinkedIn";
```

Add a new group entry in the `Groups` dictionary:
```csharp
["Social"] = [LinkedIn]
```

(`AppFeatures.All` is derived from `Groups.Values.SelectMany(...)`, so no other change is needed — it will automatically include `"LinkedIn"`.)

- [ ] **Step 3: Write the failing `AppFeatures` test**

Create `tests/MSG.BlazorApp.Tests/Permissions/AppFeaturesTests.cs`:
```csharp
using FluentAssertions;
using MSG.BlazorApp.Contracts.Permissions;

namespace MSG.BlazorApp.Tests.Permissions;

public class AppFeaturesTests
{
    [Fact]
    public void All_IncludesLinkedIn()
    {
        AppFeatures.All.Should().Contain(AppFeatures.LinkedIn);
    }

    [Fact]
    public void Permission_BuildsDotSeparatedString()
    {
        AppFeatures.Permission(AppFeatures.LinkedIn, AppFeatures.Actions.View)
            .Should().Be("LinkedIn.View");
    }
}
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~AppFeaturesTests`
Expected: PASS

- [ ] **Step 5: Create `ILinkedInApiClient` and its supporting records**

`src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInApiClient.cs`:
```csharp
namespace MSG.BlazorApp.Application.Features.LinkedIn;

public interface ILinkedInApiClient
{
    string BuildAuthorizeUrl(string scope, string redirectUri, string state);
    Task<LinkedInTokenResult> ExchangeCodeAsync(string code, string redirectUri, CancellationToken ct = default);
    Task<LinkedInTokenResult> RefreshTokenAsync(string refreshToken, CancellationToken ct = default);
    Task<LinkedInUserInfo> GetUserInfoAsync(string accessToken, CancellationToken ct = default);
    Task<LinkedInImageUploadTarget> InitializeImageUploadAsync(string accessToken, string authorUrn, CancellationToken ct = default);
    Task UploadImageBinaryAsync(string uploadUrl, string accessToken, byte[] imageBytes, CancellationToken ct = default);
    Task<string> CreatePostAsync(string accessToken, LinkedInCreatePostPayload payload, CancellationToken ct = default);
}

public record LinkedInTokenResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string? RefreshToken,
    DateTimeOffset? RefreshTokenExpiresAt,
    string Scope);

public record LinkedInUserInfo(string Sub, string Name);

public record LinkedInImageUploadTarget(string UploadUrl, string ImageUrn);

public record LinkedInCreatePostPayload(
    string AuthorUrn,
    string Commentary,
    string? ArticleUrl,
    string? ImageUrn);

public class LinkedInApiException : Exception
{
    public LinkedInApiException(string message) : base(message)
    {
    }
}
```

- [ ] **Step 6: Create `ILinkedInConnectionService`**

`src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInConnectionService.cs`:
```csharp
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;

namespace MSG.BlazorApp.Application.Features.LinkedIn;

public interface ILinkedInConnectionService
{
    string BuildAuthorizeUrl(LinkedInConnectionType connectionType, int? organizationId);
    Task<ServiceResult> HandleCallbackAsync(string code, string state, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<LinkedInConnectionDto>>> GetConnectionsAsync(CancellationToken ct = default);
    Task<ServiceResult> DisconnectAsync(int connectionId, CancellationToken ct = default);
    Task<ServiceResult<LinkedInConnectionCredentials>> GetActiveCredentialsAsync(int connectionId, CancellationToken ct = default);
    Task RefreshExpiringConnectionsAsync(CancellationToken ct = default);
}

public record LinkedInConnectionCredentials(string AccessToken, string AuthorUrn);
```

- [ ] **Step 7: Create `ILinkedInPostService`**

`src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInPostService.cs`:
```csharp
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;

namespace MSG.BlazorApp.Application.Features.LinkedIn;

public interface ILinkedInPostService
{
    Task<ServiceResult<List<LinkedInPostDto>>> PublishAsync(CreateLinkedInPostRequest request, CancellationToken ct = default);
    Task<ServiceResult<PagedResult<LinkedInPostDto>>> GetPagedAsync(PagedLinkedInPostRequest request, CancellationToken ct = default);
}
```

- [ ] **Step 8: Write the failing validator test**

Create `tests/MSG.BlazorApp.Tests/Validators/CreateLinkedInPostRequestValidatorTests.cs`:
```csharp
using FluentAssertions;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class CreateLinkedInPostRequestValidatorTests
{
    private readonly CreateLinkedInPostRequestValidator _sut;

    public CreateLinkedInPostRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));

        _sut = new CreateLinkedInPostRequestValidator(localizer.Object);
    }

    [Fact]
    public void Commentary_Required()
    {
        var request = new CreateLinkedInPostRequest { Commentary = "", ConnectionIds = [1] };
        var result = _sut.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Commentary);
    }

    [Fact]
    public void Commentary_RejectsOver3000Characters()
    {
        var request = new CreateLinkedInPostRequest { Commentary = new string('a', 3001), ConnectionIds = [1] };
        var result = _sut.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Commentary);
    }

    [Fact]
    public void ConnectionIds_RequiresAtLeastOne()
    {
        var request = new CreateLinkedInPostRequest { Commentary = "Hello", ConnectionIds = [] };
        var result = _sut.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.ConnectionIds);
    }

    [Fact]
    public void ArticleUrl_RejectsInvalidUrl()
    {
        var request = new CreateLinkedInPostRequest { Commentary = "Hello", ConnectionIds = [1], ArticleUrl = "not-a-url" };
        var result = _sut.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.ArticleUrl);
    }

    [Fact]
    public void ArticleUrl_AllowsNull()
    {
        var request = new CreateLinkedInPostRequest { Commentary = "Hello", ConnectionIds = [1], ArticleUrl = null };
        var result = _sut.TestValidate(request);
        result.ShouldNotHaveValidationErrorFor(x => x.ArticleUrl);
    }

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        var request = new CreateLinkedInPostRequest
        {
            Commentary = "Hello LinkedIn",
            ConnectionIds = [1, 2],
            ArticleUrl = "https://example.com/article"
        };
        var result = _sut.TestValidate(request);
        result.ShouldNotHaveAnyValidationErrors();
    }
}
```

- [ ] **Step 9: Run the test to verify it fails**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~CreateLinkedInPostRequestValidatorTests`
Expected: FAIL with "CreateLinkedInPostRequestValidator could not be found" (compile error)

- [ ] **Step 10: Create the validator**

`src/MSG.BlazorApp.Application/Validators/CreateLinkedInPostRequestValidator.cs`:
```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class CreateLinkedInPostRequestValidator : AbstractValidator<CreateLinkedInPostRequest>
{
    public CreateLinkedInPostRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.Commentary)
            .NotEmpty()
            .MaximumLength(3000);

        RuleFor(x => x.ConnectionIds)
            .Must(ids => ids.Count > 0)
            .WithMessage(_ => localizer["Validation.LinkedInSelectAtLeastOneConnection"]);

        RuleFor(x => x.ArticleUrl)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out _))
            .WithMessage(_ => localizer["Validation.LinkedInInvalidArticleUrl"])
            .When(x => !string.IsNullOrWhiteSpace(x.ArticleUrl));
    }
}
```

- [ ] **Step 11: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~CreateLinkedInPostRequestValidatorTests`
Expected: PASS (6 tests)

- [ ] **Step 12: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/LinkedIn src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs src/MSG.BlazorApp.Application/Features/LinkedIn src/MSG.BlazorApp.Application/Validators/CreateLinkedInPostRequestValidator.cs tests/MSG.BlazorApp.Tests/Validators/CreateLinkedInPostRequestValidatorTests.cs tests/MSG.BlazorApp.Tests/Permissions/AppFeaturesTests.cs
git commit -m "feat: add LinkedIn contracts, AppFeatures entry, and application interfaces"
```

---

### Task 3: LinkedIn Settings & API Client

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Settings/LinkedInSettings.cs`
- Modify: `src/MSG.BlazorApp.Web/appsettings.json`
- Create: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInApiClient.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInApiClientTests.cs`

**Interfaces:**
- Consumes: `ILinkedInApiClient`, `LinkedInTokenResult`, `LinkedInUserInfo`, `LinkedInImageUploadTarget`, `LinkedInCreatePostPayload`, `LinkedInApiException` (Task 2).
- Produces: `LinkedInSettings` (`ClientId, ClientSecret, RedirectUri, ApiVersion`), `LinkedInApiClient` implementing `ILinkedInApiClient`. Task 4 and Task 5 inject `ILinkedInApiClient` directly — no other task touches `LinkedInApiClient` internals.

- [ ] **Step 1: Create `LinkedInSettings`**

`src/MSG.BlazorApp.Infrastructure/Settings/LinkedInSettings.cs`:
```csharp
namespace MSG.BlazorApp.Infrastructure.Settings;

public class LinkedInSettings
{
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
    public string ApiVersion { get; set; } = string.Empty;
}
```

- [ ] **Step 2: Add placeholder settings to `appsettings.json`**

In `src/MSG.BlazorApp.Web/appsettings.json`, change:
```json
"Features": {
  "EnableRegistration": true
},
```
to:
```json
"Features": {
  "EnableRegistration": true,
  "LinkedInEnabled": false
},
```

Add a new top-level section (anywhere alongside `"Email"`/`"Hangfire"`):
```json
"LinkedIn": {
  "ClientId": "",
  "ClientSecret": "",
  "RedirectUri": "https://localhost:5001/linkedin/callback",
  "ApiVersion": "202507"
},
```

`ClientSecret` stays empty here — supply it via `dotnet user-secrets set "LinkedIn:ClientSecret" "..." --project src/MSG.BlazorApp.Web` in development, per the project's existing secrets convention.

- [ ] **Step 3: Write the failing `LinkedInApiClient` tests**

Create `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInApiClientTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class LinkedInApiClientTests
{
    private static LinkedInApiClient CreateSut(HttpResponseMessage response, Action<HttpRequestMessage>? onRequest = null)
    {
        var handler = new StubHttpMessageHandler(response, onRequest);
        var factory = new FakeHttpClientFactory(handler);
        var settings = Options.Create(new LinkedInSettings
        {
            ClientId = "client-id",
            ClientSecret = "client-secret",
            RedirectUri = "https://localhost:5001/linkedin/callback",
            ApiVersion = "202507"
        });
        return new LinkedInApiClient(factory, settings, NullLogger<LinkedInApiClient>.Instance);
    }

    [Fact]
    public void BuildAuthorizeUrl_IncludesClientIdScopeAndState()
    {
        var sut = CreateSut(new HttpResponseMessage(HttpStatusCode.OK));

        var url = sut.BuildAuthorizeUrl("openid profile w_member_social", "https://localhost:5001/linkedin/callback", "state-value");

        url.Should().StartWith("https://www.linkedin.com/oauth/v2/authorization?");
        url.Should().Contain("client_id=client-id");
        url.Should().Contain("state=state-value");
        url.Should().Contain(Uri.EscapeDataString("openid profile w_member_social"));
    }

    [Fact]
    public async Task ExchangeCodeAsync_ParsesTokenResponse()
    {
        var json = """
        {
          "access_token": "access-token-value",
          "expires_in": 5184000,
          "refresh_token": "refresh-token-value",
          "refresh_token_expires_in": 31536000,
          "scope": "openid profile w_member_social"
        }
        """;
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var result = await sut.ExchangeCodeAsync("auth-code", "https://localhost:5001/linkedin/callback");

        result.AccessToken.Should().Be("access-token-value");
        result.RefreshToken.Should().Be("refresh-token-value");
        result.Scope.Should().Be("openid profile w_member_social");
    }

    [Fact]
    public async Task ExchangeCodeAsync_ThrowsOnNon2xx()
    {
        var response = new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""{"error":"invalid_request"}""", Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var act = () => sut.ExchangeCodeAsync("bad-code", "https://localhost:5001/linkedin/callback");

        await act.Should().ThrowAsync<LinkedInApiException>();
    }

    [Fact]
    public async Task GetUserInfoAsync_ParsesSubAndName()
    {
        var json = """{"sub":"abc123","name":"Test Member"}""";
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var result = await sut.GetUserInfoAsync("access-token");

        result.Sub.Should().Be("abc123");
        result.Name.Should().Be("Test Member");
    }

    [Fact]
    public async Task InitializeImageUploadAsync_ParsesUploadUrlAndImageUrn()
    {
        var json = """
        {
          "value": {
            "uploadUrlExpiresAt": 1650567510704,
            "uploadUrl": "https://www.linkedin.com/dms-uploads/example",
            "image": "urn:li:image:abc123"
          }
        }
        """;
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var result = await sut.InitializeImageUploadAsync("access-token", "urn:li:person:abc123");

        result.UploadUrl.Should().Be("https://www.linkedin.com/dms-uploads/example");
        result.ImageUrn.Should().Be("urn:li:image:abc123");
    }

    [Fact]
    public async Task CreatePostAsync_SendsExpectedBodyAndReturnsUrnFromHeader()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;
        var response = new HttpResponseMessage(HttpStatusCode.Created);
        response.Headers.Add("x-restli-id", "urn:li:share:999");

        var sut = CreateSut(response, request =>
        {
            capturedRequest = request;
            capturedBody = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        });

        var payload = new LinkedInCreatePostPayload("urn:li:person:abc123", "Hello LinkedIn", null, null);
        var urn = await sut.CreatePostAsync("access-token", payload);

        urn.Should().Be("urn:li:share:999");
        capturedRequest!.RequestUri!.ToString().Should().Be("https://api.linkedin.com/rest/posts");
        capturedBody.Should().Contain("\"author\":\"urn:li:person:abc123\"");
        capturedBody.Should().Contain("\"commentary\":\"Hello LinkedIn\"");
    }

    [Fact]
    public async Task CreatePostAsync_ThrowsWhenHeaderMissing()
    {
        var sut = CreateSut(new HttpResponseMessage(HttpStatusCode.Created));
        var payload = new LinkedInCreatePostPayload("urn:li:person:abc123", "Hello", null, null);

        var act = () => sut.CreatePostAsync("access-token", payload);

        await act.Should().ThrowAsync<LinkedInApiException>();
    }

    private sealed class FakeHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;
        public FakeHttpClientFactory(HttpMessageHandler handler) => _handler = handler;
        public HttpClient CreateClient(string name) => new(_handler);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;
        private readonly Action<HttpRequestMessage>? _onRequest;

        public StubHttpMessageHandler(HttpResponseMessage response, Action<HttpRequestMessage>? onRequest = null)
        {
            _response = response;
            _onRequest = onRequest;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            _onRequest?.Invoke(request);
            return Task.FromResult(_response);
        }
    }
}
```

- [ ] **Step 4: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInApiClientTests`
Expected: FAIL with "LinkedInApiClient could not be found" (compile error)

- [ ] **Step 5: Implement `LinkedInApiClient`**

`src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInApiClient.cs`:
```csharp
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInApiClient : ILinkedInApiClient
{
    private const string HttpClientName = "LinkedIn";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly LinkedInSettings _settings;
    private readonly ILogger<LinkedInApiClient> _logger;

    public LinkedInApiClient(IHttpClientFactory httpClientFactory, IOptions<LinkedInSettings> settings, ILogger<LinkedInApiClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    public string BuildAuthorizeUrl(string scope, string redirectUri, string state)
    {
        var query = $"response_type=code" +
            $"&client_id={Uri.EscapeDataString(_settings.ClientId)}" +
            $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
            $"&scope={Uri.EscapeDataString(scope)}" +
            $"&state={Uri.EscapeDataString(state)}";
        return $"https://www.linkedin.com/oauth/v2/authorization?{query}";
    }

    public Task<LinkedInTokenResult> ExchangeCodeAsync(string code, string redirectUri, CancellationToken ct = default) =>
        PostTokenRequestAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["client_id"] = _settings.ClientId,
            ["client_secret"] = _settings.ClientSecret,
            ["redirect_uri"] = redirectUri
        }, ct);

    public Task<LinkedInTokenResult> RefreshTokenAsync(string refreshToken, CancellationToken ct = default) =>
        PostTokenRequestAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = _settings.ClientId,
            ["client_secret"] = _settings.ClientSecret
        }, ct);

    private async Task<LinkedInTokenResult> PostTokenRequestAsync(Dictionary<string, string> form, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.PostAsync(
            "https://www.linkedin.com/oauth/v2/accessToken",
            new FormUrlEncodedContent(form), ct);

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("LinkedIn token request failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LinkedInApiException($"LinkedIn token request failed with status {(int)response.StatusCode}.");
        }

        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var now = DateTimeOffset.UtcNow;

        var accessToken = root.GetProperty("access_token").GetString()!;
        var expiresIn = root.GetProperty("expires_in").GetInt64();
        var refreshToken = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;
        DateTimeOffset? refreshExpiresAt = root.TryGetProperty("refresh_token_expires_in", out var rtExp)
            ? now.AddSeconds(rtExp.GetInt64())
            : null;
        var scope = root.TryGetProperty("scope", out var sc) ? sc.GetString() ?? string.Empty : string.Empty;

        return new LinkedInTokenResult(accessToken, now.AddSeconds(expiresIn), refreshToken, refreshExpiresAt, scope);
    }

    public async Task<LinkedInUserInfo> GetUserInfoAsync(string accessToken, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.linkedin.com/v2/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("LinkedIn userinfo request failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LinkedInApiException($"LinkedIn userinfo request failed with status {(int)response.StatusCode}.");
        }

        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var sub = root.GetProperty("sub").GetString()!;
        var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? "LinkedIn Member" : "LinkedIn Member";
        return new LinkedInUserInfo(sub, name);
    }

    public async Task<LinkedInImageUploadTarget> InitializeImageUploadAsync(string accessToken, string authorUrn, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.linkedin.com/rest/images?action=initializeUpload");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("X-Restli-Protocol-Version", "2.0.0");
        request.Headers.Add("LinkedIn-Version", _settings.ApiVersion);
        request.Content = JsonContent.Create(new { initializeUploadRequest = new { owner = authorUrn } });

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("LinkedIn initializeUpload failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LinkedInApiException($"LinkedIn image upload initialization failed with status {(int)response.StatusCode}.");
        }

        using var json = JsonDocument.Parse(body);
        var value = json.RootElement.GetProperty("value");
        return new LinkedInImageUploadTarget(
            value.GetProperty("uploadUrl").GetString()!,
            value.GetProperty("image").GetString()!);
    }

    public async Task UploadImageBinaryAsync(string uploadUrl, string accessToken, byte[] imageBytes, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Put, uploadUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = new ByteArrayContent(imageBytes);

        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            _logger.LogError("LinkedIn image binary upload failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new LinkedInApiException($"LinkedIn image binary upload failed with status {(int)response.StatusCode}.");
        }
    }

    public async Task<string> CreatePostAsync(string accessToken, LinkedInCreatePostPayload payload, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.linkedin.com/rest/posts");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("X-Restli-Protocol-Version", "2.0.0");
        request.Headers.Add("LinkedIn-Version", _settings.ApiVersion);

        object? content = payload.ImageUrn is not null
            ? new { media = new { id = payload.ImageUrn } }
            : payload.ArticleUrl is not null
                ? new { article = new { source = payload.ArticleUrl } }
                : null;

        var body = new Dictionary<string, object?>
        {
            ["author"] = payload.AuthorUrn,
            ["commentary"] = payload.Commentary,
            ["visibility"] = "PUBLIC",
            ["distribution"] = new
            {
                feedDistribution = "MAIN_FEED",
                targetEntities = Array.Empty<object>(),
                thirdPartyDistributionChannels = Array.Empty<object>()
            },
            ["lifecycleState"] = "PUBLISHED",
            ["isReshareDisabledByAuthor"] = false
        };
        if (content is not null) body["content"] = content;

        request.Content = JsonContent.Create(body);

        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var responseBody = await response.Content.ReadAsStringAsync(ct);
            _logger.LogError("LinkedIn create post failed with {StatusCode}: {Body}", (int)response.StatusCode, responseBody);
            throw new LinkedInApiException($"LinkedIn create post failed with status {(int)response.StatusCode}.");
        }

        return response.Headers.TryGetValues("x-restli-id", out var values)
            ? values.First()
            : throw new LinkedInApiException("LinkedIn create post response is missing the x-restli-id header.");
    }
}
```

- [ ] **Step 6: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInApiClientTests`
Expected: PASS (8 tests)

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Settings/LinkedInSettings.cs src/MSG.BlazorApp.Web/appsettings.json src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInApiClient.cs tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInApiClientTests.cs
git commit -m "feat: add LinkedIn API client for OAuth token exchange and post publishing"
```

---

### Task 4: LinkedIn Connection Service (OAuth, Encryption, Token Refresh)

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInConnectionServiceTests.cs`

**Interfaces:**
- Consumes: `ILinkedInConnectionService`, `LinkedInConnectionCredentials` (Task 2); `ILinkedInApiClient`, `LinkedInTokenResult`, `LinkedInUserInfo` (Task 2/3); `LinkedInConnection`, `LinkedInConnectionType` (Task 1); `LinkedInSettings` (Task 3).
- Produces: `LinkedInConnectionService` implementing `ILinkedInConnectionService`. Task 5 injects `ILinkedInConnectionService.GetActiveCredentialsAsync`. Task 6 injects `ILinkedInConnectionService.RefreshExpiringConnectionsAsync`. Task 8 injects `ILinkedInConnectionService.BuildAuthorizeUrl` / `HandleCallbackAsync`. Task 9 injects `ILinkedInConnectionService.GetConnectionsAsync` / `DisconnectAsync`.

- [ ] **Step 1: Write the failing tests**

Create `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInConnectionServiceTests.cs`:
```csharp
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

        var settings = Options.Create(new LinkedInSettings
        {
            ClientId = "client-id",
            ClientSecret = "client-secret",
            RedirectUri = "https://localhost:5001/linkedin/callback",
            ApiVersion = "202507"
        });

        _sut = new LinkedInConnectionService(
            new TestDbContextFactory(options, currentUser.Object),
            _apiClient.Object,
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
        var state = _sut.BuildAuthorizeUrl(LinkedInConnectionType.Personal, null);
        var stateValue = new Uri(state).Query.Split("state=")[1].Split('&')[0];
        var decodedState = Uri.UnescapeDataString(stateValue);

        _apiClient.Setup(c => c.ExchangeCodeAsync("auth-code", It.IsAny<string>(), It.IsAny<CancellationToken>()))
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

        _apiClient.Setup(c => c.RefreshTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new LinkedInApiException("refresh failed"));

        await _sut.RefreshExpiringConnectionsAsync();

        var saved = await _db.LinkedInConnections.AsNoTracking().FirstAsync();
        saved.IsActive.Should().BeFalse();
    }
}
```

Note: `RefreshExpiringConnectionsAsync_ApiClientThrows_MarksInactive` protects the refresh token using the test class's shared `_dataProtectionProvider` field — the same instance passed into `_sut`'s constructor — using purpose string `"MSG.BlazorApp.LinkedIn.Tokens"` (matching what `LinkedInConnectionService` uses internally in Step 3). `EphemeralDataProtectionProvider` generates a random in-memory master key per instance, so protect/unprotect only round-trips correctly when both sides share the exact same provider instance — never construct a second `new EphemeralDataProtectionProvider()` in a test that needs to decrypt something `_sut` encrypted, or vice versa.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInConnectionServiceTests`
Expected: FAIL with "LinkedInConnectionService could not be found" (compile error)

- [ ] **Step 3: Implement `LinkedInConnectionService`**

`src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs`:
```csharp
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInConnectionService : ILinkedInConnectionService
{
    private const string StatePurpose = "MSG.BlazorApp.LinkedIn.OAuthState";
    private const string TokenProtectorPurpose = "MSG.BlazorApp.LinkedIn.Tokens";
    private static readonly TimeSpan StateLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RefreshThreshold = TimeSpan.FromDays(5);

    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILinkedInApiClient _apiClient;
    private readonly LinkedInSettings _settings;
    private readonly ITimeLimitedDataProtector _stateProtector;
    private readonly IDataProtector _tokenProtector;
    private readonly ILogger<LinkedInConnectionService> _logger;

    public LinkedInConnectionService(
        IDbContextFactory<AppDbContext> dbFactory,
        ILinkedInApiClient apiClient,
        IOptions<LinkedInSettings> settings,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<LinkedInConnectionService> logger)
    {
        _dbFactory = dbFactory;
        _apiClient = apiClient;
        _settings = settings.Value;
        _stateProtector = dataProtectionProvider.CreateProtector(StatePurpose).ToTimeLimitedDataProtector();
        _tokenProtector = dataProtectionProvider.CreateProtector(TokenProtectorPurpose);
        _logger = logger;
    }

    public string BuildAuthorizeUrl(LinkedInConnectionType connectionType, int? organizationId)
    {
        var payload = $"{connectionType}|{organizationId}";
        var state = _stateProtector.Protect(payload, StateLifetime);
        var scope = connectionType == LinkedInConnectionType.Personal
            ? "openid profile w_member_social"
            : "w_organization_social";
        return _apiClient.BuildAuthorizeUrl(scope, _settings.RedirectUri, state);
    }

    public async Task<ServiceResult> HandleCallbackAsync(string code, string state, CancellationToken ct = default)
    {
        string payload;
        try
        {
            payload = _stateProtector.Unprotect(state);
        }
        catch (CryptographicException ex)
        {
            _logger.LogWarning(ex, "LinkedIn OAuth callback received an invalid or expired state value.");
            return ServiceResult.Fail("The connection request expired or was tampered with. Please try connecting again.");
        }

        var parts = payload.Split('|');
        var connectionType = Enum.Parse<LinkedInConnectionType>(parts[0]);
        int? organizationId = parts.Length > 1 && int.TryParse(parts[1], out var orgId) ? orgId : null;

        try
        {
            var tokenResult = await _apiClient.ExchangeCodeAsync(code, _settings.RedirectUri, ct);

            string authorUrn;
            string displayName;
            if (connectionType == LinkedInConnectionType.Personal)
            {
                var userInfo = await _apiClient.GetUserInfoAsync(tokenResult.AccessToken, ct);
                authorUrn = $"urn:li:person:{userInfo.Sub}";
                displayName = userInfo.Name;
            }
            else
            {
                authorUrn = $"urn:li:organization:{organizationId}";
                displayName = $"Organization {organizationId}";
            }

            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var connection = await db.LinkedInConnections
                .FirstOrDefaultAsync(c => c.ConnectionType == connectionType, ct);

            if (connection is null)
            {
                connection = new LinkedInConnection { ConnectionType = connectionType };
                db.LinkedInConnections.Add(connection);
            }

            connection.AuthorUrn = authorUrn;
            connection.DisplayName = displayName;
            connection.AccessTokenProtected = _tokenProtector.Protect(tokenResult.AccessToken);
            connection.RefreshTokenProtected = tokenResult.RefreshToken is null
                ? null
                : _tokenProtector.Protect(tokenResult.RefreshToken);
            connection.AccessTokenExpiresAt = tokenResult.AccessTokenExpiresAt;
            connection.RefreshTokenExpiresAt = tokenResult.RefreshTokenExpiresAt;
            connection.Scopes = tokenResult.Scope;
            connection.IsActive = true;

            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to complete LinkedIn OAuth callback.");
            return ServiceResult.Fail("Failed to connect the LinkedIn account. Please try again.");
        }
    }

    public async Task<ServiceResult<IReadOnlyList<LinkedInConnectionDto>>> GetConnectionsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var connections = await db.LinkedInConnections.AsNoTracking()
                .OrderBy(c => c.ConnectionType)
                .Select(c => new LinkedInConnectionDto
                {
                    Id = c.Id,
                    ConnectionType = c.ConnectionType.ToString(),
                    DisplayName = c.DisplayName,
                    IsActive = c.IsActive,
                    AccessTokenExpiresAt = c.AccessTokenExpiresAt
                })
                .ToListAsync(ct);
            return ServiceResult<IReadOnlyList<LinkedInConnectionDto>>.Ok(connections);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<LinkedInConnectionDto>>(_logger, ex, nameof(GetConnectionsAsync)); }
    }

    public async Task<ServiceResult> DisconnectAsync(int connectionId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var connection = await db.LinkedInConnections.FirstOrDefaultAsync(c => c.Id == connectionId, ct);
            if (connection is null)
                return ServiceResult.Fail("Connection not found.");

            connection.IsActive = false;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DisconnectAsync)); }
    }

    public async Task<ServiceResult<LinkedInConnectionCredentials>> GetActiveCredentialsAsync(int connectionId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var connection = await db.LinkedInConnections.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == connectionId, ct);

            if (connection is null || !connection.IsActive)
                return ServiceResult<LinkedInConnectionCredentials>.Fail("This LinkedIn connection needs to be reconnected.");

            string accessToken;
            try
            {
                accessToken = _tokenProtector.Unprotect(connection.AccessTokenProtected);
            }
            catch (CryptographicException ex)
            {
                _logger.LogWarning(ex, "Failed to decrypt LinkedIn access token for connection {ConnectionId}.", connectionId);
                return ServiceResult<LinkedInConnectionCredentials>.Fail("This LinkedIn connection needs to be reconnected.");
            }

            return ServiceResult<LinkedInConnectionCredentials>.Ok(new LinkedInConnectionCredentials(accessToken, connection.AuthorUrn));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<LinkedInConnectionCredentials>(_logger, ex, nameof(GetActiveCredentialsAsync)); }
    }

    public async Task RefreshExpiringConnectionsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var threshold = DateTimeOffset.UtcNow.Add(RefreshThreshold);

        var expiring = await db.LinkedInConnections
            .Where(c => c.IsActive && c.AccessTokenExpiresAt < threshold)
            .ToListAsync(ct);

        foreach (var connection in expiring)
        {
            if (connection.RefreshTokenProtected is null ||
                (connection.RefreshTokenExpiresAt is not null && connection.RefreshTokenExpiresAt < DateTimeOffset.UtcNow))
            {
                connection.IsActive = false;
                _logger.LogWarning("LinkedIn connection {ConnectionId} has no usable refresh token; marked inactive.", connection.Id);
                continue;
            }

            try
            {
                var refreshToken = _tokenProtector.Unprotect(connection.RefreshTokenProtected);
                var tokenResult = await _apiClient.RefreshTokenAsync(refreshToken, ct);

                connection.AccessTokenProtected = _tokenProtector.Protect(tokenResult.AccessToken);
                connection.AccessTokenExpiresAt = tokenResult.AccessTokenExpiresAt;
                if (tokenResult.RefreshToken is not null)
                {
                    connection.RefreshTokenProtected = _tokenProtector.Protect(tokenResult.RefreshToken);
                    connection.RefreshTokenExpiresAt = tokenResult.RefreshTokenExpiresAt;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to refresh LinkedIn token for connection {ConnectionId}; marked inactive.", connection.Id);
                connection.IsActive = false;
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInConnectionServiceTests`
Expected: PASS (6 tests)

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInConnectionServiceTests.cs
git commit -m "feat: add LinkedIn connection service with OAuth callback and token refresh"
```

---

### Task 5: LinkedIn Post Service (Publish & History)

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInPostService.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInPostServiceTests.cs`

**Interfaces:**
- Consumes: `ILinkedInPostService`, `CreateLinkedInPostRequest`, `PagedLinkedInPostRequest`, `LinkedInPostDto` (Task 2); `ILinkedInConnectionService.GetActiveCredentialsAsync`, `LinkedInConnectionCredentials` (Task 4); `ILinkedInApiClient.InitializeImageUploadAsync/UploadImageBinaryAsync/CreatePostAsync`, `LinkedInCreatePostPayload` (Task 3); `LinkedInPost`, `LinkedInPostStatus` (Task 1).
- Produces: `LinkedInPostService` implementing `ILinkedInPostService`. Task 10 (Composer page) calls `PublishAsync` and `GetPagedAsync` directly.

- [ ] **Step 1: Write the failing tests**

Create `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInPostServiceTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class LinkedInPostServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly Mock<ILinkedInConnectionService> _connectionService;
    private readonly Mock<ILinkedInApiClient> _apiClient;
    private readonly LinkedInPostService _sut;
    private readonly string _webRootPath;

    public LinkedInPostServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);
        _connectionService = new Mock<ILinkedInConnectionService>();
        _apiClient = new Mock<ILinkedInApiClient>();

        _webRootPath = Path.Combine(Path.GetTempPath(), "linkedin-post-service-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_webRootPath);
        var environment = new Mock<IWebHostEnvironment>();
        environment.Setup(e => e.WebRootPath).Returns(_webRootPath);

        _sut = new LinkedInPostService(
            new TestDbContextFactory(options, currentUser.Object),
            _connectionService.Object,
            _apiClient.Object,
            environment.Object,
            NullLogger<LinkedInPostService>.Instance);
    }

    public void Dispose()
    {
        _db.Dispose();
        if (Directory.Exists(_webRootPath)) Directory.Delete(_webRootPath, recursive: true);
    }

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }

    [Fact]
    public async Task PublishAsync_Success_PersistsPublishedRowWithUrn()
    {
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Ok(
                new LinkedInConnectionCredentials("access-token", "urn:li:person:abc123")));
        _apiClient.Setup(c => c.CreatePostAsync("access-token", It.IsAny<LinkedInCreatePostPayload>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("urn:li:share:999");

        var request = new CreateLinkedInPostRequest { Commentary = "Hello LinkedIn", ConnectionIds = [1] };
        var result = await _sut.PublishAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.Should().ContainSingle();
        result.Data![0].Status.Should().Be("Published");
        result.Data![0].LinkedInPostUrl.Should().Be("https://www.linkedin.com/feed/update/urn:li:share:999");

        var saved = await _db.LinkedInPosts.AsNoTracking().FirstAsync();
        saved.Status.Should().Be(LinkedInPostStatus.Published);
        saved.LinkedInPostUrn.Should().Be("urn:li:share:999");
    }

    [Fact]
    public async Task PublishAsync_OneConnectionInactive_PersistsFailedRowAndContinuesBatch()
    {
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Fail("This LinkedIn connection needs to be reconnected."));
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Ok(
                new LinkedInConnectionCredentials("access-token", "urn:li:organization:1")));
        _apiClient.Setup(c => c.CreatePostAsync("access-token", It.IsAny<LinkedInCreatePostPayload>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("urn:li:share:888");

        var request = new CreateLinkedInPostRequest { Commentary = "Hello LinkedIn", ConnectionIds = [1, 2] };
        var result = await _sut.PublishAsync(request);

        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(2);
        result.Data![0].Status.Should().Be("Failed");
        result.Data![1].Status.Should().Be("Published");

        var savedPosts = await _db.LinkedInPosts.AsNoTracking().ToListAsync();
        savedPosts.Should().HaveCount(2);
    }

    [Fact]
    public async Task PublishAsync_ApiClientThrows_PersistsFailedRowWithErrorMessage()
    {
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Ok(
                new LinkedInConnectionCredentials("access-token", "urn:li:person:abc123")));
        _apiClient.Setup(c => c.CreatePostAsync("access-token", It.IsAny<LinkedInCreatePostPayload>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new LinkedInApiException("LinkedIn create post failed with status 500."));

        var request = new CreateLinkedInPostRequest { Commentary = "Hello LinkedIn", ConnectionIds = [1] };
        var result = await _sut.PublishAsync(request);

        result.Data![0].Status.Should().Be("Failed");
        result.Data![0].ErrorMessage.Should().Contain("500");
    }

    [Fact]
    public async Task GetPagedAsync_ReturnsPagedResultsOrderedByPublishedAtDescending()
    {
        var connection = new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Personal,
            AuthorUrn = "urn:li:person:abc123",
            DisplayName = "Test Member",
            AccessTokenProtected = "irrelevant",
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(60),
            Scopes = "openid profile w_member_social"
        };
        _db.LinkedInConnections.Add(connection);
        await _db.SaveChangesAsync();

        _db.LinkedInPosts.Add(new LinkedInPost { LinkedInConnectionId = connection.Id, Commentary = "First", Status = LinkedInPostStatus.Published, PublishedAt = DateTimeOffset.UtcNow.AddHours(-2) });
        _db.LinkedInPosts.Add(new LinkedInPost { LinkedInConnectionId = connection.Id, Commentary = "Second", Status = LinkedInPostStatus.Published, PublishedAt = DateTimeOffset.UtcNow.AddHours(-1) });
        await _db.SaveChangesAsync();

        var result = await _sut.GetPagedAsync(new PagedLinkedInPostRequest { Page = 0, PageSize = 25 });

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(2);
        result.Data.Items[0].Commentary.Should().Be("Second");
        result.Data.Items[0].ConnectionDisplayName.Should().Be("Test Member");
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInPostServiceTests`
Expected: FAIL with "LinkedInPostService could not be found" (compile error)

- [ ] **Step 3: Implement `LinkedInPostService`**

`src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInPostService.cs`:
```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInPostService : ILinkedInPostService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILinkedInConnectionService _connectionService;
    private readonly ILinkedInApiClient _apiClient;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<LinkedInPostService> _logger;

    public LinkedInPostService(
        IDbContextFactory<AppDbContext> dbFactory,
        ILinkedInConnectionService connectionService,
        ILinkedInApiClient apiClient,
        IWebHostEnvironment environment,
        ILogger<LinkedInPostService> logger)
    {
        _dbFactory = dbFactory;
        _connectionService = connectionService;
        _apiClient = apiClient;
        _environment = environment;
        _logger = logger;
    }

    public async Task<ServiceResult<List<LinkedInPostDto>>> PublishAsync(CreateLinkedInPostRequest request, CancellationToken ct = default)
    {
        var results = new List<LinkedInPostDto>();

        foreach (var connectionId in request.ConnectionIds)
        {
            results.Add(await PublishToConnectionAsync(connectionId, request, ct));
        }

        return ServiceResult<List<LinkedInPostDto>>.Ok(results);
    }

    private async Task<LinkedInPostDto> PublishToConnectionAsync(int connectionId, CreateLinkedInPostRequest request, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var credentialsResult = await _connectionService.GetActiveCredentialsAsync(connectionId, ct);
        if (!credentialsResult.Success)
        {
            return await SaveResultAsync(db, new LinkedInPost
            {
                LinkedInConnectionId = connectionId,
                Commentary = request.Commentary,
                ArticleUrl = request.ArticleUrl,
                Status = LinkedInPostStatus.Failed,
                ErrorMessage = credentialsResult.Message,
                PublishedAt = DateTimeOffset.UtcNow
            }, ct);
        }

        var credentials = credentialsResult.Data!;
        string? imageUrn = null;
        string? savedImagePath = null;

        try
        {
            if (request.ImageBytes is { Length: > 0 })
            {
                var uploadTarget = await _apiClient.InitializeImageUploadAsync(credentials.AccessToken, credentials.AuthorUrn, ct);
                await _apiClient.UploadImageBinaryAsync(uploadTarget.UploadUrl, credentials.AccessToken, request.ImageBytes, ct);
                imageUrn = uploadTarget.ImageUrn;
                savedImagePath = await SaveLocalImageCopyAsync(request.ImageBytes, request.ImageFileName, ct);
            }

            var payload = new LinkedInCreatePostPayload(
                credentials.AuthorUrn,
                request.Commentary,
                imageUrn is null ? request.ArticleUrl : null,
                imageUrn);

            var postUrn = await _apiClient.CreatePostAsync(credentials.AccessToken, payload, ct);

            return await SaveResultAsync(db, new LinkedInPost
            {
                LinkedInConnectionId = connectionId,
                Commentary = request.Commentary,
                ArticleUrl = imageUrn is null ? request.ArticleUrl : null,
                ImagePath = savedImagePath,
                LinkedInPostUrn = postUrn,
                Status = LinkedInPostStatus.Published,
                PublishedAt = DateTimeOffset.UtcNow
            }, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to publish LinkedIn post for connection {ConnectionId}.", connectionId);

            return await SaveResultAsync(db, new LinkedInPost
            {
                LinkedInConnectionId = connectionId,
                Commentary = request.Commentary,
                ArticleUrl = request.ArticleUrl,
                ImagePath = savedImagePath,
                Status = LinkedInPostStatus.Failed,
                ErrorMessage = ex.Message,
                PublishedAt = DateTimeOffset.UtcNow
            }, ct);
        }
    }

    private async Task<LinkedInPostDto> SaveResultAsync(AppDbContext db, LinkedInPost post, CancellationToken ct)
    {
        db.LinkedInPosts.Add(post);
        await db.SaveChangesAsync(ct);

        var connection = await db.LinkedInConnections.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == post.LinkedInConnectionId, ct);

        return MapToDto(post, connection?.DisplayName ?? string.Empty);
    }

    private async Task<string> SaveLocalImageCopyAsync(byte[] imageBytes, string? fileName, CancellationToken ct)
    {
        var safeFileName = string.IsNullOrWhiteSpace(fileName) ? "image.jpg" : Path.GetFileName(fileName);
        var relativeDir = Path.Combine("uploads", "LinkedIn", Guid.NewGuid().ToString("N"));
        var absoluteDir = Path.Combine(_environment.WebRootPath, relativeDir);
        Directory.CreateDirectory(absoluteDir);
        var absolutePath = Path.Combine(absoluteDir, safeFileName);
        await File.WriteAllBytesAsync(absolutePath, imageBytes, ct);
        return $"/{relativeDir.Replace('\\', '/')}/{safeFileName}";
    }

    public async Task<ServiceResult<PagedResult<LinkedInPostDto>>> GetPagedAsync(PagedLinkedInPostRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.LinkedInPosts.AsNoTracking().Include(p => p.LinkedInConnection).AsQueryable();

            query = request.SortLabel switch
            {
                "PublishedAt" when request.SortAscending => query.OrderBy(x => x.PublishedAt),
                _ => query.OrderByDescending(x => x.PublishedAt)
            };

            var totalCount = await query.CountAsync(ct);
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync(ct);

            var dtos = items.Select(p => MapToDto(p, p.LinkedInConnection.DisplayName)).ToList();

            return ServiceResult<PagedResult<LinkedInPostDto>>.Ok(new PagedResult<LinkedInPostDto>
            {
                Items = dtos,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<LinkedInPostDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    private static LinkedInPostDto MapToDto(LinkedInPost post, string connectionDisplayName) => new()
    {
        Id = post.Id,
        LinkedInConnectionId = post.LinkedInConnectionId,
        ConnectionDisplayName = connectionDisplayName,
        Commentary = post.Commentary,
        ArticleUrl = post.ArticleUrl,
        ImagePath = post.ImagePath,
        LinkedInPostUrn = post.LinkedInPostUrn,
        LinkedInPostUrl = post.LinkedInPostUrn is null ? string.Empty : $"https://www.linkedin.com/feed/update/{post.LinkedInPostUrn}",
        Status = post.Status.ToString(),
        ErrorMessage = post.ErrorMessage,
        PublishedAt = post.PublishedAt
    };
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInPostServiceTests`
Expected: PASS (4 tests)

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInPostService.cs tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInPostServiceTests.cs
git commit -m "feat: add LinkedIn post service for batch publishing and history"
```

---

### Task 6: Token Refresh Recurring Job

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInTokenRefreshJob.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Jobs/RecurringJobsSetup.cs`
- Modify: `src/MSG.BlazorApp.Web/Program.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInTokenRefreshJobTests.cs`

**Interfaces:**
- Consumes: `ILinkedInConnectionService.RefreshExpiringConnectionsAsync` (Task 4).
- Produces: `LinkedInTokenRefreshJob.RefreshExpiringTokensAsync(CancellationToken)`. Task 7 registers this class as `Transient` in DI.

- [ ] **Step 1: Write the failing test**

Create `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInTokenRefreshJobTests.cs`:
```csharp
using Moq;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class LinkedInTokenRefreshJobTests
{
    [Fact]
    public async Task RefreshExpiringTokensAsync_DelegatesToConnectionService()
    {
        var connectionService = new Mock<ILinkedInConnectionService>();
        var sut = new LinkedInTokenRefreshJob(connectionService.Object);

        await sut.RefreshExpiringTokensAsync(CancellationToken.None);

        connectionService.Verify(s => s.RefreshExpiringConnectionsAsync(CancellationToken.None), Times.Once);
    }
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInTokenRefreshJobTests`
Expected: FAIL with "LinkedInTokenRefreshJob could not be found" (compile error)

- [ ] **Step 3: Implement `LinkedInTokenRefreshJob`**

`src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInTokenRefreshJob.cs`:
```csharp
using MSG.BlazorApp.Application.Features.LinkedIn;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInTokenRefreshJob
{
    private readonly ILinkedInConnectionService _connectionService;

    public LinkedInTokenRefreshJob(ILinkedInConnectionService connectionService)
    {
        _connectionService = connectionService;
    }

    public Task RefreshExpiringTokensAsync(CancellationToken ct) =>
        _connectionService.RefreshExpiringConnectionsAsync(ct);
}
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInTokenRefreshJobTests`
Expected: PASS

- [ ] **Step 5: Register the recurring job behind the feature flag**

Modify `src/MSG.BlazorApp.Infrastructure/Jobs/RecurringJobsSetup.cs` to:
```csharp
using Hangfire;
using Microsoft.Extensions.Configuration;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;

namespace MSG.BlazorApp.Infrastructure.Jobs;

public static class RecurringJobsSetup
{
    public static void RegisterAll(IRecurringJobManager manager, IConfiguration configuration)
    {
        if (configuration.GetValue<bool>("Features:LinkedInEnabled"))
        {
            manager.AddOrUpdate<LinkedInTokenRefreshJob>(
                "linkedin-token-refresh",
                x => x.RefreshExpiringTokensAsync(CancellationToken.None),
                Cron.Daily(hour: 3),
                new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
        }
    }
}
```

- [ ] **Step 6: Update the call site in `Program.cs`**

In `src/MSG.BlazorApp.Web/Program.cs`, change:
```csharp
RecurringJobsSetup.RegisterAll(recurringJobs);
```
to:
```csharp
RecurringJobsSetup.RegisterAll(recurringJobs, app.Configuration);
```

- [ ] **Step 7: Build to confirm the call-site change compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors

- [ ] **Step 8: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInTokenRefreshJob.cs src/MSG.BlazorApp.Infrastructure/Jobs/RecurringJobsSetup.cs src/MSG.BlazorApp.Web/Program.cs tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInTokenRefreshJobTests.cs
git commit -m "feat: add LinkedIn token refresh recurring job gated by feature flag"
```

---

### Task 7: Infrastructure DI Wiring

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/InfrastructureLinkedInFeatureExtensions.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/LinkedIn/InfrastructureLinkedInFeatureExtensionsTests.cs`

**Interfaces:**
- Consumes: `ILinkedInApiClient`/`LinkedInApiClient` (Task 3), `ILinkedInConnectionService`/`LinkedInConnectionService` (Task 4), `ILinkedInPostService`/`LinkedInPostService` (Task 5), `LinkedInTokenRefreshJob` (Task 6), `LinkedInSettings` (Task 3).
- Produces: `AddLinkedInFeature(this IServiceCollection, IConfiguration)` extension method. This is the single Infrastructure-layer entry point a derived project deletes to remove the feature.

- [ ] **Step 1: Write the failing DI resolution test**

Create `tests/MSG.BlazorApp.Tests/Features/LinkedIn/InfrastructureLinkedInFeatureExtensionsTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class InfrastructureLinkedInFeatureExtensionsTests
{
    [Fact]
    public void AddLinkedInFeature_RegistersAllLinkedInServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LinkedIn:ClientId"] = "client-id",
                ["LinkedIn:ClientSecret"] = "client-secret",
                ["LinkedIn:RedirectUri"] = "https://localhost:5001/linkedin/callback",
                ["LinkedIn:ApiVersion"] = "202507"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddHttpClient();

        services.AddLinkedInFeature(configuration);

        services.Any(d => d.ServiceType == typeof(ILinkedInApiClient)).Should().BeTrue();
        services.Any(d => d.ServiceType == typeof(ILinkedInConnectionService)).Should().BeTrue();
        services.Any(d => d.ServiceType == typeof(ILinkedInPostService)).Should().BeTrue();
        services.Any(d => d.ServiceType == typeof(LinkedInTokenRefreshJob)).Should().BeTrue();
    }
}
```

(Add `using Microsoft.Extensions.Logging;` and `using System.Linq;` implicitly via global usings if the test project has them; if the build reports missing usings, add `using Microsoft.Extensions.Logging;` and `using System.Linq;` at the top of the file.)

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~InfrastructureLinkedInFeatureExtensionsTests`
Expected: FAIL with "AddLinkedInFeature could not be found" (compile error)

- [ ] **Step 3: Implement the extension method**

`src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/InfrastructureLinkedInFeatureExtensions.cs`:
```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public static class InfrastructureLinkedInFeatureExtensions
{
    public static IServiceCollection AddLinkedInFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LinkedInSettings>(configuration.GetSection("LinkedIn"));
        services.AddHttpClient("LinkedIn");

        services.AddScoped<ILinkedInApiClient, LinkedInApiClient>();
        services.AddScoped<ILinkedInConnectionService, LinkedInConnectionService>();
        services.AddScoped<ILinkedInPostService, LinkedInPostService>();
        services.AddTransient<LinkedInTokenRefreshJob>();

        return services;
    }
}
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~InfrastructureLinkedInFeatureExtensionsTests`
Expected: PASS

- [ ] **Step 5: Wire the conditional call into `InfrastructureServiceExtensions`**

In `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, add the using:
```csharp
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;
```

Add before `return services;` at the end of `AddInfrastructureServices`:
```csharp
if (configuration.GetValue<bool>("Features:LinkedInEnabled"))
{
    services.AddLinkedInFeature(configuration);
}
```

- [ ] **Step 6: Build to confirm everything compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/InfrastructureLinkedInFeatureExtensions.cs src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs tests/MSG.BlazorApp.Tests/Features/LinkedIn/InfrastructureLinkedInFeatureExtensionsTests.cs
git commit -m "feat: wire LinkedIn feature DI registration behind the Features:LinkedInEnabled flag"
```

---

### Task 8: Web OAuth Endpoints

**Files:**
- Create: `src/MSG.BlazorApp.Web/Extensions/LinkedInEndpointExtensions.cs`
- Modify: `src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs`

**Interfaces:**
- Consumes: `ILinkedInConnectionService.BuildAuthorizeUrl`/`HandleCallbackAsync` (Task 4), `LinkedInConnectionType` (Task 1).
- Produces: `MapLinkedInEndpoints(this WebApplication)` — routes `GET /linkedin/connect/{type}` and `GET /linkedin/callback`. Task 9's Connections page navigates to `/linkedin/connect/{type}`.

- [ ] **Step 1: Create the endpoint extensions**

`src/MSG.BlazorApp.Web/Extensions/LinkedInEndpointExtensions.cs`:
```csharp
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;

namespace MSG.BlazorApp.Web.Extensions;

public static class LinkedInEndpointExtensions
{
    public static void MapLinkedInEndpoints(this WebApplication app)
    {
        app.MapGet("/linkedin/connect/{type}", (
            string type,
            int? organizationId,
            ILinkedInConnectionService connectionService) =>
        {
            if (!Enum.TryParse<LinkedInConnectionType>(type, ignoreCase: true, out var connectionType))
                return Results.Redirect("/admin/linkedin/connections?error=1");

            if (connectionType == LinkedInConnectionType.Organization && organizationId is null)
                return Results.Redirect("/admin/linkedin/connections?error=1");

            var url = connectionService.BuildAuthorizeUrl(connectionType, organizationId);
            return Results.Redirect(url);
        }).RequireAuthorization("Permission:LinkedIn.Add");

        app.MapGet("/linkedin/callback", async (
            string? code,
            string? state,
            ILinkedInConnectionService connectionService) =>
        {
            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
                return Results.Redirect("/admin/linkedin/connections?error=1");

            var result = await connectionService.HandleCallbackAsync(code, state);
            return Results.Redirect(result.Success
                ? "/admin/linkedin/connections?connected=1"
                : "/admin/linkedin/connections?error=1");
        }).RequireAuthorization("Permission:LinkedIn.Add");
    }
}
```

- [ ] **Step 2: Wire the conditional call into `WebEndpointExtensions`**

In `src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs`, add inside `MapWebEndpoints`, right after `app.MapAuthEndpoints();`:
```csharp
if (app.Configuration.GetValue<bool>("Features:LinkedInEnabled"))
{
    app.MapLinkedInEndpoints();
}
```

- [ ] **Step 3: Build to confirm it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors

- [ ] **Step 4: Manual verification (documented, not automated — this project does not run integration tests against a live database or an external API, and this endpoint's correctness depends on a real LinkedIn Developer App)**

With `Features:LinkedInEnabled = true` and real `LinkedIn:ClientId`/`ClientSecret` values (via user secrets) and a LinkedIn Developer App configured with redirect URI `https://localhost:5001/linkedin/callback`:
1. Run `dotnet run --project src/MSG.BlazorApp.Web`, log in as Admin.
2. Navigate to `https://localhost:5001/linkedin/connect/personal` directly — confirm it redirects to LinkedIn's OAuth consent screen.
3. Approve the consent screen — confirm it redirects back to `/admin/linkedin/connections?connected=1` (page not built until Task 9; a 404 here is expected until then, but the redirect URL itself should be reachable and return a normal ASP.NET routing response, not a 500).

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Web/Extensions/LinkedInEndpointExtensions.cs src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs
git commit -m "feat: add LinkedIn OAuth connect and callback endpoints"
```

---

### Task 9: Connections Admin Page

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor.cs`

**Interfaces:**
- Consumes: `ILinkedInConnectionService.GetConnectionsAsync`/`DisconnectAsync` (Task 4), `LinkedInConnectionDto` (Task 2), `/linkedin/connect/{type}` route (Task 8).

- [ ] **Step 1: Create the page markup**

`src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor`:
```razor
@page "/admin/linkedin/connections"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Policy = "Permission:LinkedIn.View")]

<AppPageTitle Title="@L["LinkedIn.Connections.Title"]" />

<MudText Typo="Typo.h4" Class="mb-4">@L["LinkedIn.Connections.Title"]</MudText>

<MudGrid>
    @foreach (var card in _cards)
    {
        <MudItem xs="12" sm="6">
            <MudPaper Elevation="2" Class="pa-4">
                <MudText Typo="Typo.h6" Class="mb-2">@card.Title</MudText>
                @if (card.Connection is { IsActive: true })
                {
                    <MudText>@string.Format(L["LinkedIn.Connections.ConnectedAs"], card.Connection.DisplayName)</MudText>
                    <MudText Typo="Typo.caption">@card.Connection.AccessTokenExpiresAt.ToString("yyyy-MM-dd")</MudText>
                }
                else if (card.Connection is { IsActive: false })
                {
                    <MudAlert Severity="Severity.Warning" Class="mb-2">@L["LinkedIn.Connections.ReconnectRequired"]</MudAlert>
                }
                else
                {
                    <MudText>@L["LinkedIn.Connections.NotConnected"]</MudText>
                }

                <div class="d-flex gap-2 mt-3">
                    <AuthorizeView Policy="Permission:LinkedIn.Add" Context="addCtx">
                        <MudButton Variant="Variant.Filled" Color="Color.Primary" OnClick="@(() => Connect(card.ConnectionType))">
                            @(card.Connection is null ? L["LinkedIn.Connections.ConnectPersonal"] : L["LinkedIn.Connections.Reconnect"])
                        </MudButton>
                    </AuthorizeView>
                    @if (card.Connection is { IsActive: true })
                    {
                        <AuthorizeView Policy="Permission:LinkedIn.Delete" Context="deleteCtx">
                            <MudButton Variant="Variant.Outlined" Color="Color.Error" OnClick="@(() => Disconnect(card.Connection.Id))">
                                @L["LinkedIn.Connections.Disconnect"]
                            </MudButton>
                        </AuthorizeView>
                    }
                </div>
            </MudPaper>
        </MudItem>
    }
</MudGrid>
```

- [ ] **Step 2: Create the code-behind**

`src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor.cs`:
```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Features.LinkedIn;

public partial class Connections
{
    [Inject] private ILinkedInConnectionService ConnectionService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    [SupplyParameterFromQuery] private int? Connected { get; set; }
    [SupplyParameterFromQuery] private int? Error { get; set; }

    private sealed record ConnectionCard(string Title, LinkedInConnectionType ConnectionType, LinkedInConnectionDto? Connection);

    private List<ConnectionCard> _cards = [];

    protected override async Task OnInitializedAsync()
    {
        if (Connected == 1) Notification.ShowSuccess(L["LinkedIn.Connections.ConnectSuccess"]);
        if (Error == 1) Notification.ShowError(L["LinkedIn.Connections.ConnectError"]);

        await LoadConnectionsAsync();
    }

    private async Task LoadConnectionsAsync()
    {
        var result = await ConnectionService.GetConnectionsAsync();
        var connections = result.Success ? result.Data! : [];

        _cards =
        [
            new ConnectionCard(
                L["LinkedIn.Connections.PersonalCardTitle"],
                LinkedInConnectionType.Personal,
                connections.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Personal))),
            new ConnectionCard(
                L["LinkedIn.Connections.OrganizationCardTitle"],
                LinkedInConnectionType.Organization,
                connections.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Organization)))
        ];
    }

    private async Task Connect(LinkedInConnectionType connectionType)
    {
        if (connectionType == LinkedInConnectionType.Personal)
        {
            Navigation.NavigateTo("/linkedin/connect/personal", forceLoad: true);
            return;
        }

        var parameters = new DialogParameters { ["ContentText"] = L["LinkedIn.Connections.OrganizationIdPrompt"] };
        var dialog = await DialogService.ShowAsync<LinkedInOrganizationIdDialog>(L["LinkedIn.Connections.ConnectOrganization"], parameters);
        var dialogResult = await dialog.Result;

        if (dialogResult is { Canceled: false, Data: int organizationId })
        {
            Navigation.NavigateTo($"/linkedin/connect/organization?organizationId={organizationId}", forceLoad: true);
        }
    }

    private async Task Disconnect(int connectionId)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["LinkedIn.Connections.Disconnect"],
            L["LinkedIn.Connections.Disconnect"],
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed != true) return;

        var result = await ConnectionService.DisconnectAsync(connectionId);
        if (result.Success)
        {
            Notification.ShowSuccess(L["LinkedIn.Connections.ConnectSuccess"]);
            await LoadConnectionsAsync();
        }
        else
        {
            Notification.ShowError(result.Message ?? L["LinkedIn.Connections.ConnectError"]);
        }
    }
}
```

- [ ] **Step 3: Create the small Organization-ID prompt dialog**

`src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/LinkedInOrganizationIdDialog.razor`:
```razor
@using MSG.BlazorApp.Contracts.Localization
@inject Microsoft.Extensions.Localization.IStringLocalizer<SharedResource> L

<MudDialog>
    <DialogContent>
        <MudText Class="mb-3">@L["LinkedIn.Connections.OrganizationIdPrompt"]</MudText>
        <MudNumericField T="int?" @bind-Value="_organizationId" Label="@L["LinkedIn.Connections.OrganizationIdLabel"]" Min="1" />
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">@L["Common.Cancel"]</MudButton>
        <MudButton Color="Color.Primary" Variant="Variant.Filled" OnClick="Submit" Disabled="@(_organizationId is null)">@L["Common.Save"]</MudButton>
    </DialogActions>
</MudDialog>

@code {
    [CascadingParameter] private MudBlazor.IMudDialogInstance MudDialog { get; set; } = default!;
    private int? _organizationId;

    private void Submit() => MudDialog.Close(MudBlazor.DialogResult.Ok(_organizationId!.Value));
    private void Cancel() => MudDialog.Cancel();
}
```

(This one small dialog keeps its markup and logic together in a single file, matching how other simple confirm-style dialogs in this codebase are structured — it has no meaningful logic to separate into a `.razor.cs`.)

- [ ] **Step 4: Build to confirm it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors. (The `L["LinkedIn.Connections.*"]` resx keys referenced here are added in Task 11 — `IStringLocalizer`'s indexer resolves resx keys at runtime, not compile time, so referencing a key that doesn't exist yet in the `.resx` files never breaks the build; it would only render the raw key text on the page until Task 11 adds the real translations.)

- [ ] **Step 5: Manual verification**

Run `dotnet run --project src/MSG.BlazorApp.Web`, log in as Admin, navigate to `/admin/linkedin/connections`. Confirm both cards render, "Not Connected" shows for both initially, and the Personal connect button navigates to `/linkedin/connect/personal`.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor.cs src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/LinkedInOrganizationIdDialog.razor
git commit -m "feat: add LinkedIn connections admin page"
```

---

### Task 10: Composer Page & Post History

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor.cs`

**Interfaces:**
- Consumes: `ILinkedInPostService.PublishAsync`/`GetPagedAsync` (Task 5), `ILinkedInConnectionService.GetConnectionsAsync` (Task 4), `CreateLinkedInPostRequest`, `LinkedInPostDto`, `PagedLinkedInPostRequest` (Task 2).

- [ ] **Step 1: Create the page markup**

`src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor`:
```razor
@page "/admin/linkedin/composer"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Policy = "Permission:LinkedIn.View")]
@using MSG.BlazorApp.Contracts.LinkedIn

<AppPageTitle Title="@L["LinkedIn.Composer.Title"]" />

<MudText Typo="Typo.h4" Class="mb-4">@L["LinkedIn.Composer.Title"]</MudText>

<MudPaper Elevation="2" Class="pa-4 mb-4">
    <EditForm Model="_request" OnValidSubmit="Publish">
        <FluentValidationValidator />

        <MudTextField T="string" @bind-Value="_request.Commentary" Label="@L["LinkedIn.Composer.CommentaryLabel"]"
                      Lines="6" Counter="3000" MaxLength="3000" Immediate="true" />
        <ValidationMessage For="@(() => _request.Commentary)" />

        <MudTextField T="string?" @bind-Value="_request.ArticleUrl" Label="@L["LinkedIn.Composer.ArticleUrlLabel"]" Class="mt-3" />
        <ValidationMessage For="@(() => _request.ArticleUrl)" />

        <MudFileUpload T="IBrowserFile" FilesChanged="OnImageSelected" Class="mt-3">
            <ActivatorContent>
                <MudButton Variant="Variant.Outlined" StartIcon="@Icons.Material.Filled.Image">
                    @L["LinkedIn.Composer.ImageLabel"]
                </MudButton>
            </ActivatorContent>
        </MudFileUpload>

        <MudText Typo="Typo.subtitle2" Class="mt-3">@L["LinkedIn.Composer.TargetsLabel"]</MudText>
        @foreach (var connection in _connections)
        {
            <MudCheckBox T="bool" Value="_request.ConnectionIds.Contains(connection.Id)"
                         ValueChanged="@((bool v) => ToggleConnection(connection.Id, v))"
                         Label="@connection.DisplayName" />
        }
        <ValidationMessage For="@(() => _request.ConnectionIds)" />

        <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled" Color="Color.Primary" Class="mt-3">
            @L["LinkedIn.Composer.PublishButton"]
        </MudButton>
    </EditForm>
</MudPaper>

<MudText Typo="Typo.h5" Class="mb-2">@L["LinkedIn.Composer.HistoryTitle"]</MudText>
<MudTable @ref="_table" T="LinkedInPostDto" ServerData="ServerReload" Dense="true" Hover="true">
    <HeaderContent>
        <MudTh>@L["LinkedIn.Composer.ColumnConnection"]</MudTh>
        <MudTh>@L["LinkedIn.Composer.ColumnCommentary"]</MudTh>
        <MudTh>@L["LinkedIn.Composer.ColumnStatus"]</MudTh>
        <MudTh>@L["LinkedIn.Composer.ColumnPublishedAt"]</MudTh>
        <MudTh></MudTh>
    </HeaderContent>
    <RowTemplate>
        <MudTd>@context.ConnectionDisplayName</MudTd>
        <MudTd Style="max-width:400px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">@context.Commentary</MudTd>
        <MudTd>
            <MudChip T="string" Color="@(context.Status == "Published" ? Color.Success : Color.Error)" Size="Size.Small">
                @context.Status
            </MudChip>
        </MudTd>
        <MudTd>@context.PublishedAt.ToString("yyyy-MM-dd HH:mm")</MudTd>
        <MudTd>
            @if (!string.IsNullOrEmpty(context.LinkedInPostUrl))
            {
                <MudLink Href="@context.LinkedInPostUrl" Target="_blank">@L["LinkedIn.Composer.ViewOnLinkedIn"]</MudLink>
            }
        </MudTd>
    </RowTemplate>
    <NoRecordsContent>
        <MudText Class="pa-4">@L["LinkedIn.Composer.NoRecords"]</MudText>
    </NoRecordsContent>
    <PagerContent>
        <MudTablePager PageSizeOptions="new int[] { 25, 50, 100 }" />
    </PagerContent>
</MudTable>
```

- [ ] **Step 2: Create the code-behind**

`src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor.cs`:
```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Features.LinkedIn;

public partial class Composer
{
    [Inject] private ILinkedInPostService PostService { get; set; } = default!;
    [Inject] private ILinkedInConnectionService ConnectionService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<LinkedInPostDto> _table = default!;
    private CreateLinkedInPostRequest _request = new();
    private IReadOnlyList<Contracts.LinkedIn.LinkedInConnectionDto> _connections = [];

    protected override async Task OnInitializedAsync()
    {
        var result = await ConnectionService.GetConnectionsAsync();
        _connections = result.Success
            ? result.Data!.Where(c => c.IsActive).ToList()
            : [];
    }

    private void ToggleConnection(int connectionId, bool selected)
    {
        if (selected) _request.ConnectionIds.Add(connectionId);
        else _request.ConnectionIds.Remove(connectionId);
    }

    private async Task OnImageSelected(IBrowserFile file)
    {
        using var stream = file.OpenReadStream(maxAllowedSize: 10 * 1024 * 1024);
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream);
        _request.ImageBytes = memoryStream.ToArray();
        _request.ImageFileName = file.Name;
    }

    private async Task Publish()
    {
        var result = await PostService.PublishAsync(_request);
        if (!result.Success)
        {
            Notification.ShowError(result.Message ?? L["LinkedIn.Composer.PublishPartialFailure"]);
            return;
        }

        var failedCount = result.Data!.Count(p => p.Status == "Failed");
        if (failedCount == 0)
            Notification.ShowSuccess(L["LinkedIn.Composer.PublishSuccess"]);
        else
            Notification.ShowError(L["LinkedIn.Composer.PublishPartialFailure"]);

        _request = new CreateLinkedInPostRequest();
        await _table.ReloadServerData();
    }

    private async Task<TableData<LinkedInPostDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedLinkedInPostRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = "PublishedAt",
                SortAscending = false
            };

            var result = await PostService.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<LinkedInPostDto> { Items = [], TotalItems = 0 };

            return new TableData<LinkedInPostDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<LinkedInPostDto> { Items = [], TotalItems = 0 };
        }
    }
}
```

- [ ] **Step 3: Build to confirm it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors

- [ ] **Step 4: Manual verification**

With `Features:LinkedInEnabled = true` and at least one active connection (from Task 9's manual flow), run `dotnet run --project src/MSG.BlazorApp.Web`, navigate to `/admin/linkedin/composer`, enter commentary, select a target, click Publish, and confirm a row appears in the history table with a working "View on LinkedIn" link.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor.cs
git commit -m "feat: add LinkedIn composer page with publish history table"
```

---

### Task 11: Navigation & Localization

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.es.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Consumes: `Features:LinkedInEnabled` config flag (Task 3), `Permission:LinkedIn.View` policy (Task 2's `AppFeatures.LinkedIn`).

- [ ] **Step 1: Inject `IConfiguration` in `NavMenu.razor.cs`**

Modify `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor.cs` to:
```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class NavMenu
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IConfiguration Configuration { get; set; } = default!;

    private bool LinkedInEnabled => Configuration.GetValue<bool>("Features:LinkedInEnabled");
}
```

- [ ] **Step 2: Add the nav group to `NavMenu.razor`**

In `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`, add a new block right after the closing `</AuthorizeView>` of the `Permission:AuditLog.View` block (before the final `</MudNavMenu>`):
```razor
@if (LinkedInEnabled)
{
    <AuthorizeView Policy="Permission:LinkedIn.View">
        <MudNavGroup Title="@L["Nav.Social"]" Icon="@Icons.Material.Filled.Share" Expanded="false">
            <MudNavLink Href="/admin/linkedin/connections" Icon="@Icons.Material.Filled.Link" Match="NavLinkMatch.Prefix">
                @L["Nav.LinkedInConnections"]
            </MudNavLink>
            <MudNavLink Href="/admin/linkedin/composer" Icon="@Icons.Material.Filled.PostAdd" Match="NavLinkMatch.Prefix">
                @L["Nav.LinkedInComposer"]
            </MudNavLink>
        </MudNavGroup>
    </AuthorizeView>
}
```

- [ ] **Step 3: Add resx keys**

Add the following `<data>` entries to **both** `src/MSG.BlazorApp.Contracts/Localization/SharedResource.es.resx` and `SharedResource.en-US.resx` (standard `<data name="Key" xml:space="preserve"><value>...</value></data>` format, matching the existing entries in the file):

| Key | es value | en-US value |
|---|---|---|
| `Validation.LinkedInSelectAtLeastOneConnection` | Seleccioná al menos una conexión de LinkedIn. | Select at least one LinkedIn connection. |
| `Validation.LinkedInInvalidArticleUrl` | La URL del artículo no es válida. | The article URL is not valid. |
| `LinkedIn.Connections.Title` | Conexiones de LinkedIn | LinkedIn Connections |
| `LinkedIn.Connections.PersonalCardTitle` | Perfil personal | Personal Profile |
| `LinkedIn.Connections.OrganizationCardTitle` | Página de empresa | Company Page |
| `LinkedIn.Connections.NotConnected` | No conectado | Not connected |
| `LinkedIn.Connections.ConnectedAs` | Conectado como {0} | Connected as {0} |
| `LinkedIn.Connections.ReconnectRequired` | Es necesario reconectar esta cuenta. | This account needs to be reconnected. |
| `LinkedIn.Connections.ConnectPersonal` | Conectar | Connect |
| `LinkedIn.Connections.ConnectOrganization` | Conectar página de empresa | Connect Company Page |
| `LinkedIn.Connections.Disconnect` | Desconectar | Disconnect |
| `LinkedIn.Connections.Reconnect` | Reconectar | Reconnect |
| `LinkedIn.Connections.OrganizationIdPrompt` | Ingresá el ID numérico de tu página de empresa de LinkedIn (visible en la URL de administración de la página). | Enter your LinkedIn Company Page's numeric ID (visible in the page's admin URL). |
| `LinkedIn.Connections.OrganizationIdLabel` | ID de la página | Page ID |
| `LinkedIn.Connections.ConnectSuccess` | Cuenta de LinkedIn conectada correctamente. | LinkedIn account connected successfully. |
| `LinkedIn.Connections.ConnectError` | No se pudo conectar la cuenta de LinkedIn. | Failed to connect the LinkedIn account. |
| `LinkedIn.Composer.Title` | Publicar en LinkedIn | Post to LinkedIn |
| `LinkedIn.Composer.CommentaryLabel` | Texto de la publicación | Post text |
| `LinkedIn.Composer.ArticleUrlLabel` | URL del artículo (opcional) | Article URL (optional) |
| `LinkedIn.Composer.ImageLabel` | Adjuntar imagen | Attach image |
| `LinkedIn.Composer.TargetsLabel` | Publicar en | Publish to |
| `LinkedIn.Composer.PublishButton` | Publicar | Publish |
| `LinkedIn.Composer.PublishSuccess` | Publicación enviada correctamente. | Post published successfully. |
| `LinkedIn.Composer.PublishPartialFailure` | Algunas publicaciones fallaron. Revisá el historial. | Some posts failed. Check the history below. |
| `LinkedIn.Composer.HistoryTitle` | Historial de publicaciones | Publish History |
| `LinkedIn.Composer.ColumnConnection` | Cuenta | Account |
| `LinkedIn.Composer.ColumnCommentary` | Texto | Text |
| `LinkedIn.Composer.ColumnStatus` | Estado | Status |
| `LinkedIn.Composer.ColumnPublishedAt` | Fecha | Date |
| `LinkedIn.Composer.ViewOnLinkedIn` | Ver en LinkedIn | View on LinkedIn |
| `LinkedIn.Composer.NoRecords` | Todavía no hay publicaciones. | No posts yet. |
| `Nav.Social` | Redes Sociales | Social |
| `Nav.LinkedInConnections` | Conexiones | Connections |
| `Nav.LinkedInComposer` | Publicar | Composer |

- [ ] **Step 4: Build to confirm the resx files compile**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors

- [ ] **Step 5: Manual verification**

Run `dotnet run --project src/MSG.BlazorApp.Web` with `Features:LinkedInEnabled = true`, log in as Admin, confirm the "Social" nav group appears with both links, and switch language (es/en-US) to confirm both translations render correctly.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor.cs src/MSG.BlazorApp.Contracts/Localization/SharedResource.es.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add LinkedIn nav menu entry and localization strings"
```

---

### Task 12: Migration & Final Verification

**Files:**
- Create: EF Core migration files under `src/MSG.BlazorApp.Infrastructure/Migrations/`

**Interfaces:**
- Consumes: everything from Tasks 1–11.

- [ ] **Step 1: Generate the EF Core migration**

Run:
```powershell
dotnet ef migrations add AddLinkedInFeature --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```
Expected: A new migration file is created adding the `LinkedInConnections` and `LinkedInPosts` tables.

- [ ] **Step 2: Review the generated migration**

Open the generated `*_AddLinkedInFeature.cs` file and confirm it creates exactly two tables (`LinkedInConnections`, `LinkedInPosts`) with the columns, max lengths, unique index on `ConnectionType`, and the `LinkedInPostRestrict` foreign key described in Task 1 — no unrelated model changes should appear (if any do, another entity's configuration drifted since the last migration and needs investigating before proceeding).

- [ ] **Step 3: Apply the migration to the local database**

Run:
```powershell
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```
Expected: Migration applies with 0 errors.

- [ ] **Step 4: Full solution build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors, 0 warnings introduced by this feature.

- [ ] **Step 5: Full test suite**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass, including every test added in Tasks 1–7.

- [ ] **Step 6: End-to-end manual smoke test**

With `Features:LinkedInEnabled = true`, real LinkedIn Developer App credentials in user secrets, and the app running:
1. Connect the Personal profile via `/admin/linkedin/connections` — confirm the card shows "Connected as {name}".
2. Publish a text-only post to Personal from `/admin/linkedin/composer` — confirm it appears on your actual LinkedIn feed and in the local history table with a working "View on LinkedIn" link.
3. Publish a post with an image attached — confirm the image appears on the live LinkedIn post.
4. Disconnect the Personal connection — confirm the card reverts to "Not Connected" and the composer no longer offers it as a target.
5. Set `Features:LinkedInEnabled` back to `false`, restart the app, and confirm the nav item disappears and `/admin/linkedin/connections` returns a 404 (route not mapped).

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Migrations
git commit -m "feat: add EF Core migration for LinkedIn connections and posts tables"
```
