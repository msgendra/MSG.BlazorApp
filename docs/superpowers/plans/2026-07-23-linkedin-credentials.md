# LinkedIn App Credentials Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let admins configure a separate LinkedIn OAuth Client ID/Secret per connection type (Personal, Organization) through the Connections admin page, replacing the static `appsettings.json`/User Secrets configuration — with the Client Secret never returned to the browser once saved.

**Architecture:** A new `LinkedInCredential` entity (one row per connection type) stores an encrypted Client Secret. `ILinkedInApiClient`'s OAuth methods take `clientId`/`clientSecret` as parameters instead of reading them from static config, so `LinkedInConnectionService` looks up the right type's credentials from a new `ILinkedInCredentialService` before every OAuth call. The Contracts-facing `LinkedInCredentialDto` has no field the secret could ever occupy — only a `HasClientSecret` boolean.

**Tech Stack:** .NET 10, EF Core + Npgsql, ASP.NET Core Data Protection (same protector/purpose already used for member OAuth tokens), MudBlazor, xUnit + Moq + FluentAssertions.

## Global Constraints

- Layer dependency direction: Domain ← Contracts ← Application ← Infrastructure ← Web. Never reference an outer layer from an inner one.
- Every service method that opens a DbContext uses `IDbContextFactory<AppDbContext>.CreateDbContextAsync(ct)`, rethrows `OperationCanceledException`, uses `AsNoTracking()` for read-only queries.
- All service methods return `ServiceResult`/`ServiceResult<T>` — never throw to a UI-facing caller.
- The decrypted Client Secret only ever exists inside `LinkedInCredentialSecrets` (Application layer, next to `ILinkedInCredentialService`) — never in a Contracts DTO, never logged, never returned by a method the Web layer calls.
- `LinkedInCredentialDto` (Contracts) has exactly `ConnectionType`, `ClientId`, `HasClientSecret` — no secret field exists on this type, by construction.
- `SaveAsync`: Client ID always required; Client Secret required only the first time a connection type has no existing secret (no row yet) — otherwise blank means "keep unchanged."
- Encryption reuses the existing `IDataProtector` purpose `"MSG.BlazorApp.LinkedIn.Tokens"` (same one already used for member OAuth tokens in `LinkedInConnectionService`) — no new Data Protection purpose.
- On `CryptographicException` during decrypt (e.g. after a Data Protection key-ring rotation), treat the credential as "not configured" and log a warning — never throw, matching the fix already applied to this codebase's Parameters/Email feature after a real incident there.
- Full config cutover: `LinkedIn:ClientId`/`LinkedIn:ClientSecret` are removed from `appsettings.json` entirely — no fallback path.
- Tests: xUnit + Moq + FluentAssertions in `tests/MSG.BlazorApp.Tests/`, unit tests only — no integration tests against a live database or a live LinkedIn API.
- Build/test commands: `dotnet build MSG.BlazorApp.slnx`, `dotnet test MSG.BlazorApp.slnx`.
- Migration command: `dotnet ef migrations add <Name> --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`.

---

### Task 1: Domain Entity & EF Persistence Wiring

**Files:**
- Create: `src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInCredential.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Persistence/LinkedInPersistenceTests.cs`

**Interfaces:**
- Consumes: `LinkedInConnectionType` (existing enum, `Domain/Entities/LinkedIn/LinkedInConnectionType.cs`).
- Produces: `LinkedInCredential` entity, `AppDbContext.LinkedInCredentials` `DbSet`. Later tasks depend on these exact names.

- [ ] **Step 1: Create the entity**

`src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInCredential.cs`:
```csharp
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities.LinkedIn;

public class LinkedInCredential : AuditableEntity
{
    public int Id { get; set; }
    public LinkedInConnectionType ConnectionType { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string? ClientSecretProtected { get; set; }
}
```

- [ ] **Step 2: Wire the entity into `AppDbContext`**

In `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`, add a `DbSet` property right after the existing `public DbSet<LinkedInPost> LinkedInPosts => Set<LinkedInPost>();` line (line 37):
```csharp
public DbSet<LinkedInCredential> LinkedInCredentials => Set<LinkedInCredential>();
```

Add a configuration block inside `OnModelCreating`, right after the existing `builder.Entity<LinkedInPost>(e => {...});` block (which ends around line 246) and before the `foreach (var entityType in builder.Model.GetEntityTypes())` loop:
```csharp
builder.Entity<LinkedInCredential>(e =>
{
    e.ToTable("LinkedInCredentials");
    e.Property(c => c.ConnectionType).HasConversion<string>();
    e.Property(c => c.ClientId).HasMaxLength(200).IsRequired();
    e.Property(c => c.ClientSecretProtected).HasMaxLength(4000);
    e.HasIndex(c => c.ConnectionType).IsUnique();
});
```

`LinkedInCredential` does not implement `ISoftDeletableEntity`, so the query-filter-matching rule doesn't apply here — same as `LinkedInConnection`/`LinkedInPost`.

- [ ] **Step 3: Write the failing persistence test**

Add this test method to the existing `tests/MSG.BlazorApp.Tests/Persistence/LinkedInPersistenceTests.cs` (inside the existing `LinkedInPersistenceTests` class, alongside its other `[Fact]` methods — do not create a new file or a new `_db`/constructor):
```csharp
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
```

This mirrors the existing `LinkedInConnection_ConnectionType_HasUniqueIndexConfigured` test in the same file, which already established that EF Core's InMemory provider does **not** enforce unique indexes at runtime (only the primary key) — so this test asserts against the EF model metadata directly, not a live constraint violation. Do not attempt to provoke a `DbUpdateException` here; it will not throw with the InMemory provider.

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInCredential_RoundTrip_And_UniqueIndexConfigured`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Domain/Entities/LinkedIn/LinkedInCredential.cs src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs tests/MSG.BlazorApp.Tests/Persistence/LinkedInPersistenceTests.cs
git commit -m "feat: add LinkedInCredential entity and EF persistence wiring"
```

---

### Task 2: Contracts DTO & Application Interface

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInCredentialDto.cs`
- Create: `src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInCredentialService.cs`

**Interfaces:**
- Consumes: `LinkedInConnectionType` (Domain).
- Produces: `LinkedInCredentialDto`, `ILinkedInCredentialService`, `LinkedInCredentialSecrets`. Task 3 implements the interface; Task 5 and Task 6 consume it.

- [ ] **Step 1: Create the Contracts DTO**

`src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInCredentialDto.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.LinkedIn;

public class LinkedInCredentialDto
{
    public string ConnectionType { get; init; } = string.Empty;
    public string ClientId { get; init; } = string.Empty;
    public bool HasClientSecret { get; init; }
}
```

- [ ] **Step 2: Create the Application interface**

`src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInCredentialService.cs`:
```csharp
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;

namespace MSG.BlazorApp.Application.Features.LinkedIn;

public interface ILinkedInCredentialService
{
    Task<ServiceResult<IReadOnlyList<LinkedInCredentialDto>>> GetAllAsync(CancellationToken ct = default);
    Task<ServiceResult> SaveAsync(LinkedInConnectionType connectionType, string clientId, string? newClientSecret, CancellationToken ct = default);
    Task<ServiceResult<LinkedInCredentialSecrets>> GetSecretsAsync(LinkedInConnectionType connectionType, CancellationToken ct = default);
}

public record LinkedInCredentialSecrets(string ClientId, string ClientSecret);
```

`LinkedInCredentialSecrets` carries the decrypted secret and lives here — in Application, not Contracts — so it is structurally impossible for a Razor page to receive it (Web only ever depends on Contracts DTOs for data, never on Application-internal records like this one or the existing `LinkedInConnectionCredentials`).

- [ ] **Step 3: Build to confirm it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors (no implementation exists yet, but the interface and DTO alone compile — nothing references them yet)

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInCredentialDto.cs src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInCredentialService.cs
git commit -m "feat: add LinkedIn credential contracts and application interface"
```

---

### Task 3: LinkedInCredentialService Implementation & DI Wiring

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInCredentialService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/InfrastructureLinkedInFeatureExtensions.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInCredentialServiceTests.cs`

**Interfaces:**
- Consumes: `ILinkedInCredentialService`, `LinkedInCredentialSecrets` (Task 2); `LinkedInCredential` (Task 1).
- Produces: `LinkedInCredentialService` implementing `ILinkedInCredentialService`, registered in DI. Task 5 (`LinkedInConnectionService`) and Task 6 (Web page) inject `ILinkedInCredentialService` directly — this registration must exist for either to resolve.

- [ ] **Step 1: Write the failing tests**

Create `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInCredentialServiceTests.cs`:
```csharp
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
```

Note: `otherProtector` deliberately uses a **different** `EphemeralDataProtectionProvider` instance than `_sut`'s own `_dataProtectionProvider` field — each `EphemeralDataProtectionProvider` generates its own random in-memory master key, so encrypting with one and decrypting with another genuinely reproduces a `CryptographicException`, unlike reusing the same instance (which would round-trip successfully).

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInCredentialServiceTests`
Expected: FAIL with "LinkedInCredentialService could not be found" (compile error)

- [ ] **Step 3: Implement `LinkedInCredentialService`**

`src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInCredentialService.cs`:
```csharp
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInCredentialService : ILinkedInCredentialService
{
    private const string TokenProtectorPurpose = "MSG.BlazorApp.LinkedIn.Tokens";

    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IDataProtector _protector;
    private readonly ILogger<LinkedInCredentialService> _logger;

    public LinkedInCredentialService(
        IDbContextFactory<AppDbContext> dbFactory,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<LinkedInCredentialService> logger)
    {
        _dbFactory = dbFactory;
        _protector = dataProtectionProvider.CreateProtector(TokenProtectorPurpose);
        _logger = logger;
    }

    public async Task<ServiceResult<IReadOnlyList<LinkedInCredentialDto>>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var credentials = await db.LinkedInCredentials.AsNoTracking()
                .Select(c => new LinkedInCredentialDto
                {
                    ConnectionType = c.ConnectionType.ToString(),
                    ClientId = c.ClientId,
                    HasClientSecret = c.ClientSecretProtected != null
                })
                .ToListAsync(ct);
            return ServiceResult<IReadOnlyList<LinkedInCredentialDto>>.Ok(credentials);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<LinkedInCredentialDto>>(_logger, ex, nameof(GetAllAsync)); }
    }

    public async Task<ServiceResult> SaveAsync(LinkedInConnectionType connectionType, string clientId, string? newClientSecret, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var credential = await db.LinkedInCredentials.FirstOrDefaultAsync(c => c.ConnectionType == connectionType, ct);

            if (credential is null && string.IsNullOrEmpty(newClientSecret))
                return ServiceResult.Fail("A Client Secret is required the first time you configure this connection type.");

            if (credential is null)
            {
                credential = new LinkedInCredential { ConnectionType = connectionType };
                db.LinkedInCredentials.Add(credential);
            }

            credential.ClientId = clientId;
            if (!string.IsNullOrEmpty(newClientSecret))
            {
                credential.ClientSecretProtected = _protector.Protect(newClientSecret);
            }

            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(SaveAsync)); }
    }

    public async Task<ServiceResult<LinkedInCredentialSecrets>> GetSecretsAsync(LinkedInConnectionType connectionType, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var credential = await db.LinkedInCredentials.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ConnectionType == connectionType, ct);

            if (credential is null || string.IsNullOrEmpty(credential.ClientSecretProtected))
                return ServiceResult<LinkedInCredentialSecrets>.Fail("Configure a Client ID and Secret for this connection type first.");

            string clientSecret;
            try
            {
                clientSecret = _protector.Unprotect(credential.ClientSecretProtected);
            }
            catch (CryptographicException ex)
            {
                _logger.LogWarning(ex, "Failed to decrypt LinkedIn Client Secret for connection type {ConnectionType}.", connectionType);
                return ServiceResult<LinkedInCredentialSecrets>.Fail("Configure a Client ID and Secret for this connection type first.");
            }

            return ServiceResult<LinkedInCredentialSecrets>.Ok(new LinkedInCredentialSecrets(credential.ClientId, clientSecret));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<LinkedInCredentialSecrets>(_logger, ex, nameof(GetSecretsAsync)); }
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInCredentialServiceTests`
Expected: PASS (8 tests)

- [ ] **Step 5: Register the service in DI**

In `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/InfrastructureLinkedInFeatureExtensions.cs`, add one line inside `AddLinkedInFeature`, next to the other `AddScoped` calls:
```csharp
services.AddScoped<ILinkedInCredentialService, LinkedInCredentialService>();
```
The full method body should now read:
```csharp
public static IServiceCollection AddLinkedInFeature(this IServiceCollection services, IConfiguration configuration)
{
    services.Configure<LinkedInSettings>(configuration.GetSection("LinkedIn"));
    services.AddHttpClient("LinkedIn");

    services.AddScoped<ILinkedInApiClient, LinkedInApiClient>();
    services.AddScoped<ILinkedInConnectionService, LinkedInConnectionService>();
    services.AddScoped<ILinkedInCredentialService, LinkedInCredentialService>();
    services.AddScoped<ILinkedInPostService, LinkedInPostService>();
    services.AddTransient<LinkedInTokenRefreshJob>();

    return services;
}
```

- [ ] **Step 6: Build to confirm it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInCredentialService.cs src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/InfrastructureLinkedInFeatureExtensions.cs tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInCredentialServiceTests.cs
git commit -m "feat: add LinkedInCredentialService with encrypted secret storage"
```

---

### Task 4: `ILinkedInApiClient` — Credentials as Parameters

**Files:**
- Modify: `src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInApiClient.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInApiClient.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Settings/LinkedInSettings.cs`
- Modify: `src/MSG.BlazorApp.Web/appsettings.json`
- Test: `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInApiClientTests.cs`

**Interfaces:**
- Produces: `ILinkedInApiClient.BuildAuthorizeUrl(string clientId, string scope, string redirectUri, string state)`, `ExchangeCodeAsync(string clientId, string clientSecret, string code, string redirectUri, CancellationToken ct = default)`, `RefreshTokenAsync(string clientId, string clientSecret, string refreshToken, CancellationToken ct = default)` — Task 5 calls these with values from `LinkedInCredentialSecrets`. `LinkedInSettings` now has only `RedirectUri`/`ApiVersion`.

- [ ] **Step 1: Update the interface signatures**

In `src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInApiClient.cs`, change:
```csharp
string BuildAuthorizeUrl(string scope, string redirectUri, string state);
Task<LinkedInTokenResult> ExchangeCodeAsync(string code, string redirectUri, CancellationToken ct = default);
Task<LinkedInTokenResult> RefreshTokenAsync(string refreshToken, CancellationToken ct = default);
```
to:
```csharp
string BuildAuthorizeUrl(string clientId, string scope, string redirectUri, string state);
Task<LinkedInTokenResult> ExchangeCodeAsync(string clientId, string clientSecret, string code, string redirectUri, CancellationToken ct = default);
Task<LinkedInTokenResult> RefreshTokenAsync(string clientId, string clientSecret, string refreshToken, CancellationToken ct = default);
```
Leave every other member of the interface (`GetUserInfoAsync`, `InitializeImageUploadAsync`, `UploadImageBinaryAsync`, `CreatePostAsync`, `DeletePostAsync`) and every record/exception type in that file completely unchanged.

- [ ] **Step 2: Shrink `LinkedInSettings`**

Replace the full contents of `src/MSG.BlazorApp.Infrastructure/Settings/LinkedInSettings.cs`:
```csharp
namespace MSG.BlazorApp.Infrastructure.Settings;

public class LinkedInSettings
{
    public string RedirectUri { get; set; } = string.Empty;
    public string ApiVersion { get; set; } = string.Empty;
}
```

- [ ] **Step 3: Remove ClientId/ClientSecret from `appsettings.json`**

In `src/MSG.BlazorApp.Web/appsettings.json`, change:
```json
"LinkedIn": {
  "ClientId": "",
  "ClientSecret": "",
  "RedirectUri": "https://localhost:7138/linkedin/callback",
  "ApiVersion": ""
},
```
to:
```json
"LinkedIn": {
  "RedirectUri": "https://localhost:7138/linkedin/callback",
  "ApiVersion": ""
},
```
If a `LinkedIn:ClientSecret` User Secret is set locally (`dotnet user-secrets list --project src/MSG.BlazorApp.Web`), remove it: `dotnet user-secrets remove "LinkedIn:ClientSecret" --project src/MSG.BlazorApp.Web` (and `LinkedIn:ClientId` if present). This is a local environment cleanup step, not a code change — skip it if neither key is currently set as a User Secret.

- [ ] **Step 4: Update the existing tests to match the new signatures**

In `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInApiClientTests.cs`, replace the `CreateSut` helper:
```csharp
private static LinkedInApiClient CreateSut(HttpResponseMessage response, Action<HttpRequestMessage>? onRequest = null, string apiVersion = "202507")
{
    var handler = new StubHttpMessageHandler(response, onRequest);
    var factory = new FakeHttpClientFactory(handler);
    var settings = Options.Create(new LinkedInSettings
    {
        RedirectUri = "https://localhost:5001/linkedin/callback",
        ApiVersion = apiVersion
    });
    return new LinkedInApiClient(factory, settings, NullLogger<LinkedInApiClient>.Instance);
}
```

Replace `BuildAuthorizeUrl_IncludesClientIdScopeAndState`:
```csharp
[Fact]
public void BuildAuthorizeUrl_IncludesClientIdScopeAndState()
{
    var sut = CreateSut(new HttpResponseMessage(HttpStatusCode.OK));

    var url = sut.BuildAuthorizeUrl("client-id", "openid profile w_member_social", "https://localhost:5001/linkedin/callback", "state-value");

    url.Should().StartWith("https://www.linkedin.com/oauth/v2/authorization?");
    url.Should().Contain("client_id=client-id");
    url.Should().Contain("state=state-value");
    url.Should().Contain(Uri.EscapeDataString("openid profile w_member_social"));
}
```

Replace `ExchangeCodeAsync_ParsesTokenResponse`:
```csharp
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

    var result = await sut.ExchangeCodeAsync("client-id", "client-secret", "auth-code", "https://localhost:5001/linkedin/callback");

    result.AccessToken.Should().Be("access-token-value");
    result.RefreshToken.Should().Be("refresh-token-value");
    result.Scope.Should().Be("openid profile w_member_social");
}
```

Replace `ExchangeCodeAsync_ThrowsOnNon2xx`:
```csharp
[Fact]
public async Task ExchangeCodeAsync_ThrowsOnNon2xx()
{
    var response = new HttpResponseMessage(HttpStatusCode.BadRequest)
    {
        Content = new StringContent("""{"error":"invalid_request"}""", Encoding.UTF8, "application/json")
    };
    var sut = CreateSut(response);

    var act = () => sut.ExchangeCodeAsync("client-id", "client-secret", "bad-code", "https://localhost:5001/linkedin/callback");

    await act.Should().ThrowAsync<LinkedInApiException>();
}
```

Leave every other test in the file (`CreatePostAsync_*`, `GetUserInfoAsync_*`, `InitializeImageUploadAsync_*`, `DeletePostAsync_*`) unchanged — they don't call the three methods being changed.

- [ ] **Step 5: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInApiClientTests`
Expected: FAIL with compile errors (`LinkedInSettings` no longer has `ClientId`/`ClientSecret`; `BuildAuthorizeUrl`/`ExchangeCodeAsync` called with the old argument count)

- [ ] **Step 6: Update `LinkedInApiClient`'s implementation**

In `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInApiClient.cs`, replace:
```csharp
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
```
with:
```csharp
public string BuildAuthorizeUrl(string clientId, string scope, string redirectUri, string state)
{
    var query = $"response_type=code" +
        $"&client_id={Uri.EscapeDataString(clientId)}" +
        $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
        $"&scope={Uri.EscapeDataString(scope)}" +
        $"&state={Uri.EscapeDataString(state)}";
    return $"https://www.linkedin.com/oauth/v2/authorization?{query}";
}

public Task<LinkedInTokenResult> ExchangeCodeAsync(string clientId, string clientSecret, string code, string redirectUri, CancellationToken ct = default) =>
    PostTokenRequestAsync(new Dictionary<string, string>
    {
        ["grant_type"] = "authorization_code",
        ["code"] = code,
        ["client_id"] = clientId,
        ["client_secret"] = clientSecret,
        ["redirect_uri"] = redirectUri
    }, ct);

public Task<LinkedInTokenResult> RefreshTokenAsync(string clientId, string clientSecret, string refreshToken, CancellationToken ct = default) =>
    PostTokenRequestAsync(new Dictionary<string, string>
    {
        ["grant_type"] = "refresh_token",
        ["refresh_token"] = refreshToken,
        ["client_id"] = clientId,
        ["client_secret"] = clientSecret
    }, ct);
```
`_settings` (`IOptions<LinkedInSettings>`) is still injected and still used for `EffectiveApiVersion` — do not remove the constructor parameter or the `_settings` field.

- [ ] **Step 7: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInApiClientTests`
Expected: PASS (all tests in the file, including the 3 updated and all untouched ones)

- [ ] **Step 8: Full build to catch every other call site**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: FAIL — `LinkedInConnectionService.cs` and `LinkedInConnectionServiceTests.cs` still call the old 3-argument overloads. This is expected; Task 5 fixes them. Confirm the only errors are in those two files before proceeding — if errors appear anywhere else, stop and report BLOCKED.

- [ ] **Step 9: Commit**

```bash
git add src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInApiClient.cs src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInApiClient.cs src/MSG.BlazorApp.Infrastructure/Settings/LinkedInSettings.cs src/MSG.BlazorApp.Web/appsettings.json tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInApiClientTests.cs
git commit -m "feat: make LinkedIn ClientId/ClientSecret explicit parameters on ILinkedInApiClient"
```

Note: the solution will not build cleanly until Task 5 completes — this is an intentional, short-lived intermediate state within this plan, not a defect. Do not skip Task 5.

---

### Task 5: `LinkedInConnectionService` — Look Up Credentials Per Connection Type

**Files:**
- Modify: `src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInConnectionService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs`
- Modify: `src/MSG.BlazorApp.Web/Extensions/LinkedInEndpointExtensions.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInConnectionServiceTests.cs`

**Interfaces:**
- Consumes: `ILinkedInCredentialService.GetSecretsAsync`, `LinkedInCredentialSecrets` (Task 2/3); `ILinkedInApiClient`'s new signatures (Task 4).
- Produces: `ILinkedInConnectionService.BuildAuthorizeUrlAsync(LinkedInConnectionType, int?, CancellationToken)` returning `Task<ServiceResult<string>>` — **renamed and re-signatured** from the old synchronous `BuildAuthorizeUrl`. Task 6 (Web page) does not call this directly (only the endpoint does), so no other consumer needs updating besides this task's own endpoint file.

- [ ] **Step 1: Update the interface**

In `src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInConnectionService.cs`, change:
```csharp
string BuildAuthorizeUrl(LinkedInConnectionType connectionType, int? organizationId);
```
to:
```csharp
Task<ServiceResult<string>> BuildAuthorizeUrlAsync(LinkedInConnectionType connectionType, int? organizationId, CancellationToken ct = default);
```
Leave every other member of the interface and the `LinkedInConnectionCredentials` record unchanged.

- [ ] **Step 2: Write the failing tests**

In `tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInConnectionServiceTests.cs`, replace the constructor to add a mocked `ILinkedInCredentialService` with a default success setup (so every pre-existing test keeps working without modification), and update the one test that calls `BuildAuthorizeUrl` synchronously:

Replace the field declarations and constructor:
```csharp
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
```

Replace the state-manufacturing lines at the top of `HandleCallbackAsync_PersonalConnection_CreatesConnectionWithEncryptedTokens`:
```csharp
var state = _sut.BuildAuthorizeUrl(LinkedInConnectionType.Personal, null);
var stateValue = new Uri(state).Query.Split("state=")[1].Split('&')[0];
var decodedState = Uri.UnescapeDataString(stateValue);
```
with:
```csharp
var authorizeResult = await _sut.BuildAuthorizeUrlAsync(LinkedInConnectionType.Personal, null);
var stateValue = new Uri(authorizeResult.Data!).Query.Split("state=")[1].Split('&')[0];
var decodedState = Uri.UnescapeDataString(stateValue);
```
In that same test method, the existing `ExchangeCodeAsync` mock setup uses the old 3-argument signature and will not compile against the new one — replace:
```csharp
_apiClient.Setup(c => c.ExchangeCodeAsync("auth-code", It.IsAny<string>(), It.IsAny<CancellationToken>()))
    .ReturnsAsync(new LinkedInTokenResult("access-token", DateTimeOffset.UtcNow.AddDays(60), "refresh-token", DateTimeOffset.UtcNow.AddDays(365), "openid profile w_member_social"));
```
with:
```csharp
_apiClient.Setup(c => c.ExchangeCodeAsync(It.IsAny<string>(), It.IsAny<string>(), "auth-code", It.IsAny<string>(), It.IsAny<CancellationToken>()))
    .ReturnsAsync(new LinkedInTokenResult("access-token", DateTimeOffset.UtcNow.AddDays(60), "refresh-token", DateTimeOffset.UtcNow.AddDays(365), "openid profile w_member_social"));
```
The `GetUserInfoAsync` setup and every assertion in that test method are unaffected (that method's signature didn't change) — leave them exactly as they are.

Also fix the pre-existing `RefreshExpiringConnectionsAsync_ApiClientThrows_MarksInactive` test elsewhere in this same file — its `RefreshTokenAsync` mock setup uses the old 2-argument signature and will not compile against the new one either. Replace:
```csharp
_apiClient.Setup(c => c.RefreshTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
    .ThrowsAsync(new LinkedInApiException("refresh failed"));
```
with:
```csharp
_apiClient.Setup(c => c.RefreshTokenAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
    .ThrowsAsync(new LinkedInApiException("refresh failed"));
```
Nothing else in that test method changes.

Add three new tests, anywhere among the existing `[Fact]` methods:
```csharp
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
```

Add `using MSG.BlazorApp.Contracts.LinkedIn;` to the file's usings if not already present (needed for `LinkedInCredentialSecrets` — it's actually in `MSG.BlazorApp.Application.Features.LinkedIn`, already imported via the existing `using MSG.BlazorApp.Application.Features.LinkedIn;` line, so no new using is required).

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInConnectionServiceTests`
Expected: FAIL with compile errors (`LinkedInConnectionService`'s constructor doesn't accept `ILinkedInCredentialService` yet; `BuildAuthorizeUrlAsync` doesn't exist yet)

- [ ] **Step 4: Update `LinkedInConnectionService`**

In `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs`:

Add the field and constructor parameter:
```csharp
private readonly IDbContextFactory<AppDbContext> _dbFactory;
private readonly ILinkedInApiClient _apiClient;
private readonly ILinkedInCredentialService _credentialService;
private readonly LinkedInSettings _settings;
private readonly ITimeLimitedDataProtector _stateProtector;
private readonly IDataProtector _tokenProtector;
private readonly ILogger<LinkedInConnectionService> _logger;

public LinkedInConnectionService(
    IDbContextFactory<AppDbContext> dbFactory,
    ILinkedInApiClient apiClient,
    ILinkedInCredentialService credentialService,
    IOptions<LinkedInSettings> settings,
    IDataProtectionProvider dataProtectionProvider,
    ILogger<LinkedInConnectionService> logger)
{
    _dbFactory = dbFactory;
    _apiClient = apiClient;
    _credentialService = credentialService;
    _settings = settings.Value;
    _stateProtector = dataProtectionProvider.CreateProtector(StatePurpose).ToTimeLimitedDataProtector();
    _tokenProtector = dataProtectionProvider.CreateProtector(TokenProtectorPurpose);
    _logger = logger;
}
```

Replace `BuildAuthorizeUrl`:
```csharp
public string BuildAuthorizeUrl(LinkedInConnectionType connectionType, int? organizationId)
{
    var payload = $"{connectionType}|{organizationId}";
    var state = _stateProtector.Protect(payload, StateLifetime);
    var scope = connectionType == LinkedInConnectionType.Personal
        ? "openid profile w_member_social"
        : "w_organization_social";
    return _apiClient.BuildAuthorizeUrl(scope, _settings.RedirectUri, state);
}
```
with:
```csharp
public async Task<ServiceResult<string>> BuildAuthorizeUrlAsync(LinkedInConnectionType connectionType, int? organizationId, CancellationToken ct = default)
{
    var secretsResult = await _credentialService.GetSecretsAsync(connectionType, ct);
    if (!secretsResult.Success)
        return ServiceResult<string>.Fail(secretsResult.Message ?? "Configure a Client ID and Secret for this connection type first.");

    var payload = $"{connectionType}|{organizationId}";
    var state = _stateProtector.Protect(payload, StateLifetime);
    var scope = connectionType == LinkedInConnectionType.Personal
        ? "openid profile w_member_social"
        : "w_organization_social";
    var url = _apiClient.BuildAuthorizeUrl(secretsResult.Data!.ClientId, scope, _settings.RedirectUri, state);
    return ServiceResult<string>.Ok(url);
}
```

In `HandleCallbackAsync`, inside the existing `try` block, right after the `var connectionType = ...` / `var organizationId = ...` lines and before `var tokenResult = await _apiClient.ExchangeCodeAsync(code, _settings.RedirectUri, ct);`, insert:
```csharp
var secretsResult = await _credentialService.GetSecretsAsync(connectionType, ct);
if (!secretsResult.Success)
    return ServiceResult.Fail(secretsResult.Message ?? "Configure a Client ID and Secret for this connection type first.");
```
Then change:
```csharp
var tokenResult = await _apiClient.ExchangeCodeAsync(code, _settings.RedirectUri, ct);
```
to:
```csharp
var tokenResult = await _apiClient.ExchangeCodeAsync(secretsResult.Data!.ClientId, secretsResult.Data!.ClientSecret, code, _settings.RedirectUri, ct);
```
The rest of `HandleCallbackAsync`'s body (the `catch` blocks, the personal-vs-organization branching, the DB upsert) stays exactly as it already is.

In `RefreshExpiringConnectionsAsync`, inside the `foreach (var connection in expiring)` loop, right after the existing "no usable refresh token" check block (the `if (connection.RefreshTokenProtected is null || ...) { connection.IsActive = false; ...; continue; }`) and before the inner `try`, insert:
```csharp
var secretsResult = await _credentialService.GetSecretsAsync(connection.ConnectionType, ct);
if (!secretsResult.Success)
{
    _logger.LogWarning("No LinkedIn credentials configured for connection type {ConnectionType}; connection {ConnectionId} marked inactive.", connection.ConnectionType, connection.Id);
    connection.IsActive = false;
    continue;
}
```
Then inside the `try` block, change:
```csharp
var refreshToken = _tokenProtector.Unprotect(connection.RefreshTokenProtected);
var tokenResult = await _apiClient.RefreshTokenAsync(refreshToken, ct);
```
to:
```csharp
var refreshToken = _tokenProtector.Unprotect(connection.RefreshTokenProtected);
var tokenResult = await _apiClient.RefreshTokenAsync(secretsResult.Data!.ClientId, secretsResult.Data!.ClientSecret, refreshToken, ct);
```
The rest of that method (updating `connection.AccessTokenProtected`/etc., the outer `catch` blocks, the final `SaveChangesAsync`) stays exactly as it already is.

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LinkedInConnectionServiceTests`
Expected: PASS (9 tests — 6 existing + 3 new)

- [ ] **Step 6: Update `LinkedInEndpointExtensions`'s `/linkedin/connect/{type}` handler**

In `src/MSG.BlazorApp.Web/Extensions/LinkedInEndpointExtensions.cs`, replace:
```csharp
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
```
with:
```csharp
app.MapGet("/linkedin/connect/{type}", async (
    string type,
    int? organizationId,
    ILinkedInConnectionService connectionService) =>
{
    if (!Enum.TryParse<LinkedInConnectionType>(type, ignoreCase: true, out var connectionType))
        return Results.Redirect("/admin/linkedin/connections?error=1");

    if (connectionType == LinkedInConnectionType.Organization && organizationId is null)
        return Results.Redirect("/admin/linkedin/connections?error=1");

    var urlResult = await connectionService.BuildAuthorizeUrlAsync(connectionType, organizationId);
    return urlResult.Success
        ? Results.Redirect(urlResult.Data!)
        : Results.Redirect("/admin/linkedin/connections?error=1");
}).RequireAuthorization("Permission:LinkedIn.Add");
```
The `/linkedin/callback` handler in the same file is unaffected — leave it exactly as it is.

- [ ] **Step 7: Full build and full test suite**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass (this confirms Task 6's UI, not yet written, isn't the only remaining piece — the whole backend is buildable and green at this point)

- [ ] **Step 8: Commit**

```bash
git add src/MSG.BlazorApp.Application/Features/LinkedIn/ILinkedInConnectionService.cs src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs src/MSG.BlazorApp.Web/Extensions/LinkedInEndpointExtensions.cs tests/MSG.BlazorApp.Tests/Features/LinkedIn/LinkedInConnectionServiceTests.cs
git commit -m "feat: look up LinkedIn credentials per connection type before OAuth calls"
```

---

### Task 6: Connections Page — Credentials UI

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Consumes: `ILinkedInCredentialService.GetAllAsync`/`SaveAsync` (Task 3), `LinkedInCredentialDto` (Task 2).

- [ ] **Step 1: Update the code-behind**

Replace the full contents of `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor.cs`:
```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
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
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    [SupplyParameterFromQuery] private int? Connected { get; set; }
    [SupplyParameterFromQuery] private int? Error { get; set; }

    private sealed record ConnectionCard(
        string Title,
        LinkedInConnectionType ConnectionType,
        LinkedInConnectionDto? Connection,
        LinkedInCredentialDto? Credential);

    private ILinkedInConnectionService? _connectionService;
    private ILinkedInCredentialService? _credentialService;
    private bool _featureDisabled;
    private List<ConnectionCard> _cards = [];
    private readonly Dictionary<LinkedInConnectionType, string> _clientIdInputs = new();
    private readonly Dictionary<LinkedInConnectionType, string> _clientSecretInputs = new();

    protected override async Task OnInitializedAsync()
    {
        _connectionService = ServiceProvider.GetService<ILinkedInConnectionService>();
        _credentialService = ServiceProvider.GetService<ILinkedInCredentialService>();
        if (_connectionService is null || _credentialService is null)
        {
            _featureDisabled = true;
            return;
        }

        if (Connected == 1) Notification.ShowSuccess(L["LinkedIn.Connections.ConnectSuccess"]);
        if (Error == 1) Notification.ShowError(L["LinkedIn.Connections.ConnectError"]);

        await LoadConnectionsAsync();
    }

    private async Task LoadConnectionsAsync()
    {
        var connectionsResult = await _connectionService!.GetConnectionsAsync();
        var connections = connectionsResult.Success ? connectionsResult.Data! : [];

        var credentialsResult = await _credentialService!.GetAllAsync();
        var credentials = credentialsResult.Success ? credentialsResult.Data! : [];

        _cards =
        [
            new ConnectionCard(
                L["LinkedIn.Connections.PersonalCardTitle"],
                LinkedInConnectionType.Personal,
                connections.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Personal)),
                credentials.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Personal))),
            new ConnectionCard(
                L["LinkedIn.Connections.OrganizationCardTitle"],
                LinkedInConnectionType.Organization,
                connections.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Organization)),
                credentials.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Organization)))
        ];

        foreach (var card in _cards)
        {
            _clientIdInputs[card.ConnectionType] = card.Credential?.ClientId ?? string.Empty;
            _clientSecretInputs[card.ConnectionType] = string.Empty;
        }
    }

    private string GetClientIdInput(LinkedInConnectionType type) => _clientIdInputs.GetValueOrDefault(type, string.Empty);
    private void SetClientIdInput(LinkedInConnectionType type, string value) => _clientIdInputs[type] = value;
    private string GetClientSecretInput(LinkedInConnectionType type) => _clientSecretInputs.GetValueOrDefault(type, string.Empty);
    private void SetClientSecretInput(LinkedInConnectionType type, string value) => _clientSecretInputs[type] = value;

    private static bool CanConnect(ConnectionCard card) =>
        !string.IsNullOrWhiteSpace(card.Credential?.ClientId) && card.Credential.HasClientSecret;

    private async Task SaveCredentials(LinkedInConnectionType connectionType)
    {
        var clientId = GetClientIdInput(connectionType);
        if (string.IsNullOrWhiteSpace(clientId))
        {
            Notification.ShowError(L["LinkedIn.Connections.ClientIdRequired"]);
            return;
        }

        var secretInput = GetClientSecretInput(connectionType);
        var newClientSecret = string.IsNullOrEmpty(secretInput) ? null : secretInput;

        var result = await _credentialService!.SaveAsync(connectionType, clientId, newClientSecret);
        if (result.Success)
        {
            Notification.ShowSuccess(L["LinkedIn.Connections.CredentialsSaved"]);
            SetClientSecretInput(connectionType, string.Empty);
            await LoadConnectionsAsync();
        }
        else
        {
            Notification.ShowError(result.Message ?? L["LinkedIn.Connections.CredentialsSaveError"]);
        }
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

        var result = await _connectionService!.DisconnectAsync(connectionId);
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

- [ ] **Step 2: Update the page markup**

Replace the full contents of `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor`:
```razor
@page "/admin/linkedin/connections"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Policy = "Permission:LinkedIn.View")]

<AppPageTitle Title="@L["LinkedIn.Connections.Title"]" />

@if (_featureDisabled)
{
    <MudAlert Severity="Severity.Info" Class="mt-4">@L["LinkedIn.FeatureDisabled"]</MudAlert>
}
else
{
    <MudText Typo="Typo.h4" Class="mb-4">@L["LinkedIn.Connections.Title"]</MudText>

    <MudGrid>
        @foreach (var card in _cards)
        {
            <MudItem xs="12" sm="6">
                <MudPaper Elevation="2" Class="pa-4">
                    <MudText Typo="Typo.h6" Class="mb-2">@card.Title</MudText>

                    <AuthorizeView Policy="Permission:LinkedIn.Edit" Context="editCtx">
                        <MudTextField T="string"
                                      Value="@GetClientIdInput(card.ConnectionType)"
                                      ValueChanged="@((string v) => SetClientIdInput(card.ConnectionType, v))"
                                      Label="@L["LinkedIn.Connections.ClientIdLabel"]"
                                      Margin="Margin.Dense"
                                      Class="mb-2" />
                        <MudTextField T="string"
                                      Value="@GetClientSecretInput(card.ConnectionType)"
                                      ValueChanged="@((string v) => SetClientSecretInput(card.ConnectionType, v))"
                                      Label="@L["LinkedIn.Connections.ClientSecretLabel"]"
                                      Placeholder="@(card.Credential is { HasClientSecret: true } ? L["LinkedIn.Connections.ClientSecretSet"] : L["LinkedIn.Connections.ClientSecretNotSet"])"
                                      InputType="InputType.Password"
                                      Margin="Margin.Dense"
                                      Class="mb-2" />
                        <MudButton Variant="Variant.Outlined" Size="Size.Small" OnClick="@(() => SaveCredentials(card.ConnectionType))" Class="mb-3">
                            @L["LinkedIn.Connections.SaveCredentials"]
                        </MudButton>
                    </AuthorizeView>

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
                            <MudButton Variant="Variant.Filled" Color="Color.Primary" Disabled="@(!CanConnect(card))" OnClick="@(() => Connect(card.ConnectionType))">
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
}
```

- [ ] **Step 3: Add the new resx keys**

Add these entries to **both** `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` (the neutral/default Spanish file) and `SharedResource.en-US.resx`, matching the existing `<data name="..." xml:space="preserve"><value>...</value></data>` format already used for the other `LinkedIn.Connections.*` keys in the same files:

| Key | es value | en-US value |
|---|---|---|
| `LinkedIn.Connections.ClientIdLabel` | ID de cliente | Client ID |
| `LinkedIn.Connections.ClientSecretLabel` | Secreto de cliente | Client Secret |
| `LinkedIn.Connections.ClientSecretSet` | ●●●● (ya configurado) | ●●●● (already set) |
| `LinkedIn.Connections.ClientSecretNotSet` | No configurado | Not set |
| `LinkedIn.Connections.SaveCredentials` | Guardar credenciales | Save Credentials |
| `LinkedIn.Connections.CredentialsSaved` | Credenciales guardadas correctamente. | Credentials saved successfully. |
| `LinkedIn.Connections.CredentialsSaveError` | No se pudieron guardar las credenciales. | Failed to save the credentials. |
| `LinkedIn.Connections.ClientIdRequired` | El ID de cliente es obligatorio. | Client ID is required. |

- [ ] **Step 4: Build to confirm it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors

- [ ] **Step 5: Manual verification**

Run `dotnet run --project src/MSG.BlazorApp.Web` with `Features:LinkedInEnabled = true`, log in as Admin, navigate to `/admin/linkedin/connections`. Confirm: both cards show empty Client ID/Secret fields and "Not set" placeholder initially; the Connect button is disabled; entering a Client ID and Secret and clicking "Save Credentials" enables Connect, shows a success toast, and the Secret field clears back to empty while the placeholder now reads "●●●● (already set)"; reloading the page still shows the Client ID (plaintext) but the Secret field stays empty with the "already set" placeholder — confirming the secret itself was never sent back to the browser.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor.cs src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add LinkedIn credentials UI to the Connections admin page"
```

---

### Task 7: Migration & Final Verification

**Files:**
- Create: EF Core migration files under `src/MSG.BlazorApp.Infrastructure/Migrations/`

**Interfaces:**
- Consumes: everything from Tasks 1–6.

- [ ] **Step 1: Generate the EF Core migration**

Run:
```powershell
dotnet ef migrations add AddLinkedInCredentials --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```
Expected: A new migration file is created adding the `LinkedInCredentials` table.

- [ ] **Step 2: Review the generated migration**

Open the generated `*_AddLinkedInCredentials.cs` file and confirm it creates exactly one new table (`LinkedInCredentials`) with `ConnectionType` (string-converted), `ClientId` (max length 200, required), `ClientSecretProtected` (max length 4000, nullable), and a unique index on `ConnectionType` — no unrelated model changes should appear (if any do, another entity's configuration drifted since the last migration and needs investigating before proceeding).

- [ ] **Step 3: Apply the migration to the local database**

Run:
```powershell
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```
Expected: Migration applies with 0 errors.

- [ ] **Step 4: Full solution build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds with 0 errors, 0 new warnings introduced by this feature.

- [ ] **Step 5: Full test suite**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass, including every test added or modified in Tasks 1–6.

- [ ] **Step 6: End-to-end manual smoke test**

With `Features:LinkedInEnabled = true` and the app running:
1. Navigate to `/admin/linkedin/connections` — confirm both cards show "Not set" and the Connect buttons are disabled.
2. Enter a real LinkedIn Developer App's Client ID and Client Secret for Personal, save — confirm the Connect button becomes enabled.
3. Click Connect — confirm the OAuth redirect to LinkedIn now uses the Client ID you just entered (not any previously-hardcoded value), and completes successfully.
4. Repeat for Organization with a different (or the same) LinkedIn Developer App's credentials.
5. Confirm `appsettings.json` no longer contains `LinkedIn:ClientId`/`LinkedIn:ClientSecret` and the app still starts and connects correctly without them.

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Migrations
git commit -m "feat: add EF Core migration for LinkedInCredentials table"
```
