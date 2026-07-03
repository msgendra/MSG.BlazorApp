# ItemCategories API Controller Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a REST controller to `MSG.BlazorApp.Api` for managing `ItemCategory` resources, enforcing the same fine-grained `Permission:<Feature>.<Action>` policy-claims authorization the Blazor Web app already uses — per `docs/superpowers/specs/2026-07-02-itemcategories-api-controller-design.md`.

**Architecture:** Relocate the Web-coupled permission-authorization classes to `Infrastructure` so both `Web` and `Api` share them; extract permission-claim computation into `IPermissionService` so both cookie sign-in and JWT issuance use one source of truth; extend the JWT with `"Permission"` claims; add automatic FluentValidation via `SharpGrip.FluentValidation.AutoValidation` (the currently-recommended integration, since FluentValidation's own ASP.NET Core pipeline is no longer recommended and doesn't support the async rules this project already uses); add `ItemCategoriesController` calling the existing `IItemCategoryService` unchanged except for `CreateAsync`'s return type.

**Tech Stack:** .NET 10, ASP.NET Core MVC Controllers, ASP.NET Core Identity, FluentValidation 12.1.1, `SharpGrip.FluentValidation.AutoValidation.Mvc` 2.0.0.

## Global Constraints

- Clean Architecture dependency rule unchanged: `Api` references `Infrastructure` only.
- Tests project rule: unit tests only, no integration tests against a live database. Any HTTP-pipeline test builds a bare `TestServer` registering only what it needs (mirroring the existing `MeEndpointTests` pattern) — never `AddInfrastructureServices`.
- Controllers translate `ServiceResult` failures into HTTP status codes; no exceptions escape for expected failure paths.
- Route: `api/item-categories` (kebab-case, explicit `[Route]`, not the `[controller]` token — matches the Web app's `/catalog/item-categories`).
- Policy names: `Permission:ItemCategories.View` / `.Add` / `.Edit` / `.Delete` — exact strings, matching `ItemCategoryList.razor`'s existing `[Authorize(Policy = "Permission:ItemCategories.View")]`.
- Error-message-based HTTP mapping (only for this controller): `"Access denied."` → 403, `"Category not found."` → 404, `"Cannot delete a category that has related items."` → 409, anything else → 400.
- `SharpGrip.FluentValidation.AutoValidation.Mvc` pinned at exactly `2.0.0` (confirmed current latest on nuget.org at plan-writing time).
- Verify every task with `dotnet build MSG.BlazorApp.slnx` and a full `dotnet test MSG.BlazorApp.slnx` at the end.

---

### Task 1: Relocate permission-authorization classes to Infrastructure

**Files:**
- Move: `src/MSG.BlazorApp.Web/Authorization/PermissionRequirement.cs` → `src/MSG.BlazorApp.Infrastructure/Authorization/PermissionRequirement.cs`
- Move: `src/MSG.BlazorApp.Web/Authorization/PermissionPolicyProvider.cs` → `src/MSG.BlazorApp.Infrastructure/Authorization/PermissionPolicyProvider.cs`
- Move: `src/MSG.BlazorApp.Web/Authorization/PermissionAuthorizationHandler.cs` → `src/MSG.BlazorApp.Infrastructure/Authorization/PermissionAuthorizationHandler.cs`
- Modify: `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Authorization/PermissionAuthorizationHandlerTests.cs`

**Interfaces:**
- Produces: `MSG.BlazorApp.Infrastructure.Authorization.PermissionRequirement(string Permission)`, `PermissionPolicyProvider`, `PermissionAuthorizationHandler` — same public shape as before, new namespace only. Later tasks do not reference these directly (they're wired via DI policy names, not type references), but Task 5's `ItemCategoriesValidationTests` registers them manually in a bare test host.

This is a pure relocation — no behavior changes. The three classes have zero actual Web-specific dependencies (verified: only `Microsoft.AspNetCore.Authorization` abstractions), which is exactly why `Api` (which cannot reference `Web`) needs them moved to the shared `Infrastructure` layer instead.

- [ ] **Step 1: Update the existing test's `using` first (this will fail to compile — that's expected)**

Edit `tests/MSG.BlazorApp.Tests/Authorization/PermissionAuthorizationHandlerTests.cs`, change:
```csharp
using MSG.BlazorApp.Web.Authorization;
```
to:
```csharp
using MSG.BlazorApp.Infrastructure.Authorization;
```

- [ ] **Step 2: Verify it fails to compile**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: **compile error** — `MSG.BlazorApp.Infrastructure.Authorization` does not contain `PermissionAuthorizationHandler`/`PermissionRequirement` yet.

- [ ] **Step 3: Move the three files**

Create `src/MSG.BlazorApp.Infrastructure/Authorization/PermissionRequirement.cs`:
```csharp
using Microsoft.AspNetCore.Authorization;

namespace MSG.BlazorApp.Infrastructure.Authorization;

public record PermissionRequirement(string Permission) : IAuthorizationRequirement;
```

Create `src/MSG.BlazorApp.Infrastructure/Authorization/PermissionAuthorizationHandler.cs`:
```csharp
using Microsoft.AspNetCore.Authorization;

namespace MSG.BlazorApp.Infrastructure.Authorization;

public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.HasClaim("Permission", requirement.Permission))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
```

Create `src/MSG.BlazorApp.Infrastructure/Authorization/PermissionPolicyProvider.cs`:
```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace MSG.BlazorApp.Infrastructure.Authorization;

public class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private const string PermissionPrefix = "Permission:";
    private readonly DefaultAuthorizationPolicyProvider _fallback;

    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    {
        _fallback = new DefaultAuthorizationPolicyProvider(options);
    }

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(PermissionPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var permission = policyName[PermissionPrefix.Length..];
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(permission))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return _fallback.GetPolicyAsync(policyName);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() =>
        _fallback.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() =>
        _fallback.GetFallbackPolicyAsync();
}
```

Delete the three old files under `src/MSG.BlazorApp.Web/Authorization/`.

- [ ] **Step 4: Move the registrations from Web to Infrastructure**

Edit `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs` — remove the `using MSG.BlazorApp.Web.Authorization;` line and these two lines:
```csharp
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
```
Also remove the `using Microsoft.AspNetCore.Authorization;` line if nothing else in the file uses it after this removal (check by searching the rest of the file for `Authorization`-namespace types before deleting the using).

Edit `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` — add to the top usings:
```csharp
using Microsoft.AspNetCore.Authorization;
using MSG.BlazorApp.Infrastructure.Authorization;
```
and add these two lines inside `AddInfrastructureServices`, near the other `AddScoped`/`AddSingleton` calls:
```csharp
services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
```

- [ ] **Step 5: Verify the build succeeds and the relocated test passes**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: `Build succeeded.`

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~PermissionAuthorizationHandlerTests"`
Expected: `Passed! - Failed: 0, Passed: 4`

- [ ] **Step 6: Full test suite check**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: all tests pass (no regressions in `Web` — this was a pure relocation).

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Authorization src/MSG.BlazorApp.Web/Authorization src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs tests/MSG.BlazorApp.Tests/Authorization/PermissionAuthorizationHandlerTests.cs
git commit -m "refactor: move permission-authorization classes from Web to Infrastructure"
```

---

### Task 2: Extract shared permission-claim computation into IPermissionService

**Files:**
- Modify: `src/MSG.BlazorApp.Application/Interfaces/IPermissionService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/PermissionService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ApplicationUserClaimsPrincipalFactory.cs`
- Test: `tests/MSG.BlazorApp.Tests/Services/PermissionServiceTests.cs` (extend existing file)

**Interfaces:**
- Consumes: nothing new from Task 1.
- Produces: `IPermissionService.GetPermissionClaimValuesAsync(IList<string> roleNames, CancellationToken ct = default) : Task<IReadOnlyList<string>>` — Task 3's `AuthController` calls this exact signature.

This extracts the "Admin gets every permission, else look up `FeaturePermission` rows for these roles" logic currently inlined in `ApplicationUserClaimsPrincipalFactory.GenerateClaimsAsync` (lines computing `roleNames`/`granted` — see current file) into a reusable method on the existing `PermissionService`, which already has the `IDbContextFactory<AppDbContext>` it needs (no new constructor dependency).

**Note on test scope:** the spec suggested adding `ApplicationUserClaimsPrincipalFactoryTests` if none exist. Deliberately skipped here: `GenerateClaimsAsync` is `protected override`, only reachable through the base `UserClaimsPrincipalFactory<TUser,TRole>.CreateAsync`, whose base implementation depends on several other `UserManager`/`RoleManager` virtual calls (`GetUserIdAsync`, `GetUserNameAsync`, `SupportsUserClaim`, etc.) that would need extensive additional mocking unrelated to this change, for a real risk of a flaky or subtly-wrong test. The actual new business logic (`GetPermissionClaimValuesAsync`) already gets thorough, low-risk coverage in `PermissionServiceTests` using the project's established real-`AppDbContext` test pattern (no mocking fragility). Task 5's final manual smoke test (Step 12) exercises the full login → claims → authorization chain end-to-end as the practical substitute.

- [ ] **Step 1: Write the failing tests**

Append to `tests/MSG.BlazorApp.Tests/Services/PermissionServiceTests.cs`, just before the final closing `}` of the class:
```csharp

    // ── GetPermissionClaimValuesAsync ────────────────────────────────────────

    [Fact]
    public async Task GetPermissionClaimValuesAsync_ReturnsEveryPermission_WhenAdminRole()
    {
        var result = await _sut.GetPermissionClaimValuesAsync(new List<string> { "Admin" });

        result.Should().HaveCount(AppFeatures.All.Count * AppFeatures.Actions.All.Count);
        result.Should().Contain(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Delete));
    }

    [Fact]
    public async Task GetPermissionClaimValuesAsync_ReturnsGrantedPermissionsOnly_ForNonAdminRole()
    {
        var role = await SeedRoleAsync("Manager");
        _db.FeaturePermissions.Add(new FeaturePermission
        {
            RoleId = role.Id, Feature = AppFeatures.ItemCategories,
            CanView = true, CanAdd = true, CanEdit = false, CanDelete = false
        });
        await _db.SaveChangesAsync();

        var result = await _sut.GetPermissionClaimValuesAsync(new List<string> { "Manager" });

        result.Should().BeEquivalentTo(new[]
        {
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.View),
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Add)
        });
    }

    [Fact]
    public async Task GetPermissionClaimValuesAsync_ReturnsEmpty_WhenRoleHasNoPermissions()
    {
        var role = await SeedRoleAsync("User");

        var result = await _sut.GetPermissionClaimValuesAsync(new List<string> { "User" });

        result.Should().BeEmpty();
    }
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~PermissionServiceTests"`
Expected: **compile error** — `PermissionService`/`IPermissionService` do not have `GetPermissionClaimValuesAsync` yet.

- [ ] **Step 3: Add the method to IPermissionService**

Edit `src/MSG.BlazorApp.Application/Interfaces/IPermissionService.cs`, add inside the interface:
```csharp
    Task<IReadOnlyList<string>> GetPermissionClaimValuesAsync(
        IList<string> roleNames, CancellationToken ct = default);
```

- [ ] **Step 4: Implement it in PermissionService**

Edit `src/MSG.BlazorApp.Infrastructure/Services/PermissionService.cs`, add this method to the class (after `SaveRolePermissionsAsync`, before the closing brace):
```csharp
    public async Task<IReadOnlyList<string>> GetPermissionClaimValuesAsync(
        IList<string> roleNames, CancellationToken ct = default)
    {
        if (roleNames.Any(r => r.Equals("Admin", StringComparison.OrdinalIgnoreCase)))
        {
            return AppFeatures.All
                .SelectMany(feature => AppFeatures.Actions.All
                    .Select(action => AppFeatures.Permission(feature, action)))
                .ToList();
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var roleIds = await db.Roles
            .Where(r => roleNames.Contains(r.Name!))
            .Select(r => r.Id)
            .ToListAsync(ct);

        var permissions = await db.FeaturePermissions
            .AsNoTracking()
            .Where(fp => roleIds.Contains(fp.RoleId))
            .ToListAsync(ct);

        var granted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fp in permissions)
        {
            if (fp.CanView)   granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.View));
            if (fp.CanAdd)    granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Add));
            if (fp.CanEdit)   granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Edit));
            if (fp.CanDelete) granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Delete));
        }

        return granted.ToList();
    }
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~PermissionServiceTests"`
Expected: `Passed! - Failed: 0, Passed: 9` (6 existing + 3 new)

- [ ] **Step 6: Refactor ApplicationUserClaimsPrincipalFactory to use the shared method**

Replace the full contents of `src/MSG.BlazorApp.Infrastructure/Services/ApplicationUserClaimsPrincipalFactory.cs`:
```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ApplicationUserClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>
{
    private readonly IPermissionService _permissionService;

    public ApplicationUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor,
        IPermissionService permissionService)
        : base(userManager, roleManager, optionsAccessor)
    {
        _permissionService = permissionService;
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        if (!string.IsNullOrWhiteSpace(user.FullName))
            identity.AddClaim(new Claim(AppClaimTypes.FullName, user.FullName));

        if (!string.IsNullOrEmpty(user.Avatar))
            identity.AddClaim(new Claim(AppClaimTypes.AvatarUrl, user.Avatar));

        var settings = UserSettingsSerializer.Deserialize(user.UserSettings);
        identity.AddClaim(new Claim(AppClaimTypes.UserSettings, UserSettingsSerializer.Serialize(settings)));

        var roleNames = await UserManager.GetRolesAsync(user);
        var permissions = await _permissionService.GetPermissionClaimValuesAsync(roleNames);

        foreach (var p in permissions)
            identity.AddClaim(new Claim("Permission", p));

        return identity;
    }
}
```
Note this removes the now-unused `IDbContextFactory<AppDbContext>` dependency, and the `Microsoft.EntityFrameworkCore`/`MSG.BlazorApp.Infrastructure.Persistence`/`MSG.BlazorApp.Contracts.Permissions` usings that supported the old inline query — they are no longer needed since the query now lives in `PermissionService`.

- [ ] **Step 7: Full build and test check**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: `Build succeeded.` with no new warnings (confirms no unused-using warnings were left behind).

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: all tests pass.

- [ ] **Step 8: Commit**

```bash
git add src/MSG.BlazorApp.Application/Interfaces/IPermissionService.cs src/MSG.BlazorApp.Infrastructure/Services/PermissionService.cs src/MSG.BlazorApp.Infrastructure/Services/ApplicationUserClaimsPrincipalFactory.cs tests/MSG.BlazorApp.Tests/Services/PermissionServiceTests.cs
git commit -m "refactor: extract permission-claim computation into IPermissionService"
```

---

### Task 3: Add Permission claims to JWT issuance

**Files:**
- Modify: `src/MSG.BlazorApp.Api/Services/IJwtTokenService.cs`
- Modify: `src/MSG.BlazorApp.Api/Services/JwtTokenService.cs`
- Modify: `src/MSG.BlazorApp.Api/Controllers/AuthController.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Api/JwtTokenServiceTests.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Api/AuthControllerTests.cs`

**Interfaces:**
- Consumes: `IPermissionService.GetPermissionClaimValuesAsync(IList<string>, CancellationToken)` from Task 2.
- Produces: `IJwtTokenService.GenerateToken(ApplicationUser user, IEnumerable<string> roles, IEnumerable<string> permissions) : (string AccessToken, DateTime ExpiresAtUtc)` — the signature every future caller must use.

Without this task, `[Authorize(Policy = "Permission:...")]` would reject every JWT-authenticated API caller regardless of their actual permissions, since the JWT currently carries no `"Permission"` claims at all.

- [ ] **Step 1: Write the failing tests**

Replace the full contents of `tests/MSG.BlazorApp.Tests/Api/JwtTokenServiceTests.cs`:
```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Api.Settings;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Tests.Api;

public class JwtTokenServiceTests
{
    private static JwtTokenService CreateSut(int expiryMinutes = 60) =>
        new(Options.Create(new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            SigningKey = "this-is-a-test-signing-key-with-at-least-32-bytes",
            AccessTokenExpiryMinutes = expiryMinutes
        }));

    [Fact]
    public void GenerateToken_IncludesExpectedClaims()
    {
        var sut = CreateSut();
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };

        var (accessToken, _) = sut.GenerateToken(
            user, new[] { "Admin", "Manager" }, new[] { "ItemCategories.View", "ItemCategories.Add" });

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        jwt.Subject.Should().Be("user-1");
        jwt.Claims.Should().Contain(c => c.Type == ClaimTypes.Email && c.Value == "x@x.com");
        jwt.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value)
            .Should().BeEquivalentTo("Admin", "Manager");
        jwt.Claims.Where(c => c.Type == "Permission").Select(c => c.Value)
            .Should().BeEquivalentTo("ItemCategories.View", "ItemCategories.Add");
        jwt.Issuer.Should().Be("test-issuer");
        jwt.Audiences.Should().Contain("test-audience");
    }

    [Fact]
    public void GenerateToken_RespectsConfiguredExpiry()
    {
        var sut = CreateSut(expiryMinutes: 5);
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };

        var (_, expiresAtUtc) = sut.GenerateToken(user, Array.Empty<string>(), Array.Empty<string>());

        expiresAtUtc.Should().BeCloseTo(DateTime.UtcNow.AddMinutes(5), TimeSpan.FromSeconds(5));
    }
}
```

Replace the full contents of `tests/MSG.BlazorApp.Tests/Api/AuthControllerTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MSG.BlazorApp.Api.Controllers;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Api;

public class AuthControllerTests
{
    private readonly Mock<IAuthService> _authServiceMock = new();
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly Mock<IJwtTokenService> _tokenServiceMock = new();
    private readonly Mock<IPermissionService> _permissionServiceMock = new();
    private readonly AuthController _sut;

    public AuthControllerTests()
    {
        _userManagerMock = MockHelpers.CreateUserManager();
        _sut = new AuthController(
            _authServiceMock.Object, _userManagerMock.Object, _tokenServiceMock.Object, _permissionServiceMock.Object);
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_WhenCredentialsInvalid()
    {
        _authServiceMock.Setup(s => s.ValidateCredentialsAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(ServiceResult<string>.Fail("Invalid email or password."));

        var result = await _sut.Login(new LoginRequest { Email = "x@x.com", Password = "wrong" });

        result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_WhenUserLookupFails()
    {
        _authServiceMock.Setup(s => s.ValidateCredentialsAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(ServiceResult<string>.Ok("user-1"));
        _userManagerMock.Setup(m => m.FindByIdAsync("user-1")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.Login(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task Login_ReturnsToken_WhenCredentialsValid()
    {
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };
        var roles = new List<string> { "Admin" };
        var permissions = new List<string> { "ItemCategories.View" };
        _authServiceMock.Setup(s => s.ValidateCredentialsAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(ServiceResult<string>.Ok("user-1"));
        _userManagerMock.Setup(m => m.FindByIdAsync("user-1")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.GetRolesAsync(user)).ReturnsAsync(roles);
        _permissionServiceMock
            .Setup(s => s.GetPermissionClaimValuesAsync(roles, It.IsAny<CancellationToken>()))
            .ReturnsAsync(permissions);
        _tokenServiceMock
            .Setup(t => t.GenerateToken(
                user,
                It.Is<IEnumerable<string>>(r => r.Contains("Admin")),
                It.Is<IEnumerable<string>>(p => p.Contains("ItemCategories.View"))))
            .Returns(("signed-token", DateTime.UtcNow.AddHours(1)));

        var result = await _sut.Login(new LoginRequest { Email = "x@x.com", Password = "pass" });

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var response = okResult.Value.Should().BeOfType<LoginResponse>().Subject;
        response.AccessToken.Should().Be("signed-token");
        _permissionServiceMock.Verify(
            s => s.GetPermissionClaimValuesAsync(roles, It.IsAny<CancellationToken>()), Times.Once);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~JwtTokenServiceTests|FullyQualifiedName~AuthControllerTests"`
Expected: **compile error** — `GenerateToken` doesn't accept a `permissions` argument yet, and `AuthController`'s constructor doesn't accept an `IPermissionService` yet.

- [ ] **Step 3: Update IJwtTokenService**

Replace the full contents of `src/MSG.BlazorApp.Api/Services/IJwtTokenService.cs`:
```csharp
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Api.Services;

public interface IJwtTokenService
{
    (string AccessToken, DateTime ExpiresAtUtc) GenerateToken(
        ApplicationUser user, IEnumerable<string> roles, IEnumerable<string> permissions);
}
```

- [ ] **Step 4: Update JwtTokenService**

Edit `src/MSG.BlazorApp.Api/Services/JwtTokenService.cs`, change the method signature and add the permission claims:
```csharp
    public (string AccessToken, DateTime ExpiresAtUtc) GenerateToken(
        ApplicationUser user, IEnumerable<string> roles, IEnumerable<string> permissions)
    {
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_settings.AccessTokenExpiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        if (!string.IsNullOrEmpty(user.Email))
            claims.Add(new Claim(ClaimTypes.Email, user.Email));

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(permissions.Select(p => new Claim("Permission", p)));

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SigningKey));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAtUtc);
    }
```
(Only the method signature and the one new `claims.AddRange(...)` line change — everything else in the file stays the same.)

- [ ] **Step 5: Update AuthController**

Replace the full contents of `src/MSG.BlazorApp.Api/Controllers/AuthController.cs`:
```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenService _tokenService;
    private readonly IPermissionService _permissionService;

    public AuthController(
        IAuthService authService,
        UserManager<ApplicationUser> userManager,
        IJwtTokenService tokenService,
        IPermissionService permissionService)
    {
        _authService = authService;
        _userManager = userManager;
        _tokenService = tokenService;
        _permissionService = permissionService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var validation = await _authService.ValidateCredentialsAsync(request);
        if (!validation.Success || validation.Data is null)
            return Unauthorized(new { message = validation.Message });

        var user = await _userManager.FindByIdAsync(validation.Data);
        if (user is null)
            return Unauthorized(new { message = "Invalid email or password." });

        var roles = await _userManager.GetRolesAsync(user);
        var permissions = await _permissionService.GetPermissionClaimValuesAsync(roles);
        var (accessToken, expiresAtUtc) = _tokenService.GenerateToken(user, roles, permissions);

        return Ok(new LoginResponse(accessToken, expiresAtUtc));
    }
}

public record LoginResponse(string AccessToken, DateTime ExpiresAtUtc);
```

- [ ] **Step 6: Run tests to verify they pass**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~JwtTokenServiceTests|FullyQualifiedName~AuthControllerTests"`
Expected: `Passed! - Failed: 0, Passed: 5`

- [ ] **Step 7: Full build and test check**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"` — expect success.
Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"` — expect all passing (also updates `MeEndpointTests`' manual `JwtTokenService` instantiation call site — check it still compiles; if it fails because it calls `GenerateToken` with only 2 args, add a third empty-array argument there too).

If `tests/MSG.BlazorApp.Tests/Api/MeEndpointTests.cs` fails to compile because it calls `tokenService.GenerateToken(user, new[] { "Admin" })` with only two arguments, update that call to:
```csharp
var (accessToken, _) = tokenService.GenerateToken(user, new[] { "Admin" }, Array.Empty<string>());
```

- [ ] **Step 8: Commit**

```bash
git add src/MSG.BlazorApp.Api/Services/IJwtTokenService.cs src/MSG.BlazorApp.Api/Services/JwtTokenService.cs src/MSG.BlazorApp.Api/Controllers/AuthController.cs tests/MSG.BlazorApp.Tests/Api/JwtTokenServiceTests.cs tests/MSG.BlazorApp.Tests/Api/AuthControllerTests.cs tests/MSG.BlazorApp.Tests/Api/MeEndpointTests.cs
git commit -m "feat(api): embed Permission claims in issued JWTs"
```

---

### Task 4: Extend IItemCategoryService.CreateAsync to return the created DTO

**Files:**
- Modify: `src/MSG.BlazorApp.Application/Interfaces/IItemCategoryService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`
- Test: `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs` (extend existing file)

**Interfaces:**
- Produces: `IItemCategoryService.CreateAsync(CreateItemCategoryRequest, CancellationToken) : Task<ServiceResult<ItemCategoryDto>>` — Task 5's controller calls this exact signature and reads `.Data.Id` for the `Location` header.

This is required for a proper REST `201 Created` response with `Location` header (confirmed via Context7 as standard ASP.NET Core practice) — `CreateAsync` currently returns plain `ServiceResult` with no way to know the new row's id. The one existing caller, `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor.cs:57`, uses `var result = await ItemCategoryService.CreateAsync(_model);` and only reads `.Success`/`.Message` — unaffected by the added `.Data`.

- [ ] **Step 1: Write the failing test**

Add to `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs`, right after the existing `CreateAsync_PersistsEntity` test:
```csharp
    [Fact]
    public async Task CreateAsync_ReturnsCreatedDtoWithId()
    {
        var request = new CreateItemCategoryRequest { Name = "Electronics", Description = "Gadgets" };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Id.Should().BePositive();
        result.Data.Name.Should().Be("Electronics");
        result.Data.Description.Should().Be("Gadgets");
    }
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~CreateAsync_ReturnsCreatedDtoWithId"`
Expected: **compile error** — `CreateAsync` returns `ServiceResult`, which has no `.Data` of type `ItemCategoryDto`.

- [ ] **Step 3: Update IItemCategoryService**

Edit `src/MSG.BlazorApp.Application/Interfaces/IItemCategoryService.cs`, change:
```csharp
    Task<ServiceResult> CreateAsync(CreateItemCategoryRequest request, CancellationToken ct = default);
```
to:
```csharp
    Task<ServiceResult<ItemCategoryDto>> CreateAsync(CreateItemCategoryRequest request, CancellationToken ct = default);
```

- [ ] **Step 4: Update ItemCategoryService.CreateAsync**

Edit `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`, replace the `CreateAsync` method body:
```csharp
    public async Task<ServiceResult<ItemCategoryDto>> CreateAsync(CreateItemCategoryRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Add)))
            return ServiceResult<ItemCategoryDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var entity = new ItemCategory
            {
                Name = request.Name,
                Description = request.Description,
                ImageUrl = request.ImageUrl
            };
            db.ItemCategories.Add(entity);
            await db.SaveChangesAsync(ct);
            return ServiceResult<ItemCategoryDto>.Ok(MapToDto(entity));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult<ItemCategoryDto>.Fail(ex.Message); }
    }
```
(`MapToDto` is the existing private static method at the bottom of this file — reused as-is. `db.SaveChangesAsync` populates `entity.Id`/`entity.CreatedAt`/`entity.CreatedBy` via EF Core's identity/audit machinery before `MapToDto` reads them.)

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~ItemCategoryServiceTests"`
Expected: all `ItemCategoryServiceTests` pass, including the existing `CreateAsync_PersistsEntity` and `CreateAsync_ReturnsFail_WhenNoAddPermission` tests (both only check `.Success`/`.Message`, unaffected by the type change) and the new `CreateAsync_ReturnsCreatedDtoWithId`.

- [ ] **Step 6: Full build and test check**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"` — expect success (confirms `ItemCategoryCreateDialog.razor.cs`'s `var result = await ItemCategoryService.CreateAsync(_model);` still compiles unchanged).
Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"` — expect all passing.

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Application/Interfaces/IItemCategoryService.cs src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs
git commit -m "feat: CreateAsync returns the created ItemCategoryDto"
```

---

### Task 5: ItemCategoriesController with automatic validation

**Files:**
- Modify: `src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj`
- Modify: `src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`
- Create: `src/MSG.BlazorApp.Api/Controllers/ItemCategoriesController.cs`
- Test: `tests/MSG.BlazorApp.Tests/Api/ItemCategoriesControllerTests.cs`
- Test: `tests/MSG.BlazorApp.Tests/Api/ItemCategoriesValidationTests.cs`

**Interfaces:**
- Consumes: `IItemCategoryService` (existing, `CreateAsync` now returns `ServiceResult<ItemCategoryDto>` per Task 4), `PermissionPolicyProvider`/`PermissionAuthorizationHandler` (Task 1, registered via `AddInfrastructureServices`), `IJwtTokenService.GenerateToken` (Task 3 signature) for the validation test's token.
- Produces: `ItemCategoriesController` with actions `GetPaged`, `GetById`, `Create`, `Update`, `Delete` — route `api/item-categories`.

- [ ] **Step 1: Add the SharpGrip package**

Edit `src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj`, in the `PackageReference` `ItemGroup`, add:
```xml
    <PackageReference Include="SharpGrip.FluentValidation.AutoValidation.Mvc" Version="2.0.0" />
```

Run: `dotnet restore "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: restore succeeds.

- [ ] **Step 2: Wire automatic validation into AddApiServices**

Edit `src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`, add to the usings:
```csharp
using SharpGrip.FluentValidation.AutoValidation.Mvc.Extensions;
```
and add this line right after `services.AddControllers();`:
```csharp
        services.AddFluentValidationAutoValidation();
```
(The validators themselves are already registered by `AddApplicationServices()`, called earlier in `Program.cs` — this only adds the MVC filter that invokes them automatically.)

- [ ] **Step 3: Write the failing controller unit tests**

Create `tests/MSG.BlazorApp.Tests/Api/ItemCategoriesControllerTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MSG.BlazorApp.Api.Controllers;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.ItemCategories;

namespace MSG.BlazorApp.Tests.Api;

public class ItemCategoriesControllerTests
{
    private readonly Mock<IItemCategoryService> _serviceMock = new();
    private readonly ItemCategoriesController _sut;

    public ItemCategoriesControllerTests()
    {
        _sut = new ItemCategoriesController(_serviceMock.Object);
    }

    [Fact]
    public async Task GetPaged_ReturnsOk_WhenSuccessful()
    {
        var paged = new PagedResult<ItemCategoryDto> { Items = [], TotalCount = 0, Page = 0, PageSize = 25 };
        _serviceMock.Setup(s => s.GetPagedAsync(It.IsAny<PagedItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PagedResult<ItemCategoryDto>>.Ok(paged));

        var result = await _sut.GetPaged(new PagedItemCategoryRequest(), CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(paged);
    }

    [Fact]
    public async Task GetPaged_ReturnsBadRequest_WhenServiceFails()
    {
        _serviceMock.Setup(s => s.GetPagedAsync(It.IsAny<PagedItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PagedResult<ItemCategoryDto>>.Fail("boom"));

        var result = await _sut.GetPaged(new PagedItemCategoryRequest(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task GetById_ReturnsOk_WhenFound()
    {
        var dto = new ItemCategoryDto { Id = 1, Name = "Books" };
        _serviceMock.Setup(s => s.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemCategoryDto>.Ok(dto));

        var result = await _sut.GetById(1, CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(dto);
    }

    [Fact]
    public async Task GetById_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.GetByIdAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemCategoryDto>.Fail("Category not found."));

        var result = await _sut.GetById(99, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Create_ReturnsCreatedAtAction_WhenSuccessful()
    {
        var dto = new ItemCategoryDto { Id = 5, Name = "Books" };
        _serviceMock.Setup(s => s.CreateAsync(It.IsAny<CreateItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemCategoryDto>.Ok(dto));

        var result = await _sut.Create(new CreateItemCategoryRequest { Name = "Books" }, CancellationToken.None);

        var created = result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.ActionName.Should().Be(nameof(ItemCategoriesController.GetById));
        created.RouteValues!["id"].Should().Be(5);
        created.Value.Should().Be(dto);
    }

    [Fact]
    public async Task Create_ReturnsForbid_WhenAccessDenied()
    {
        _serviceMock.Setup(s => s.CreateAsync(It.IsAny<CreateItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemCategoryDto>.Fail("Access denied."));

        var result = await _sut.Create(new CreateItemCategoryRequest { Name = "Books" }, CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task Update_ReturnsBadRequest_WhenRouteAndBodyIdMismatch()
    {
        var result = await _sut.Update(1, new UpdateItemCategoryRequest { Id = 2, Name = "Books" }, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
        _serviceMock.Verify(s => s.UpdateAsync(It.IsAny<UpdateItemCategoryRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_ReturnsNoContent_WhenSuccessful()
    {
        _serviceMock.Setup(s => s.UpdateAsync(It.IsAny<UpdateItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok());

        var result = await _sut.Update(1, new UpdateItemCategoryRequest { Id = 1, Name = "Books" }, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Update_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.UpdateAsync(It.IsAny<UpdateItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Category not found."));

        var result = await _sut.Update(1, new UpdateItemCategoryRequest { Id = 1, Name = "Books" }, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Delete_ReturnsNoContent_WhenSuccessful()
    {
        _serviceMock.Setup(s => s.DeleteAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok());

        var result = await _sut.Delete(1, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_ReturnsConflict_WhenHasRelatedItems()
    {
        _serviceMock.Setup(s => s.DeleteAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Cannot delete a category that has related items."));

        var result = await _sut.Delete(1, CancellationToken.None);

        result.Should().BeOfType<ConflictObjectResult>();
    }

    [Fact]
    public async Task Delete_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.DeleteAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Category not found."));

        var result = await _sut.Delete(1, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }
}
```

- [ ] **Step 4: Run tests to verify they fail**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~ItemCategoriesControllerTests"`
Expected: **compile error** — `ItemCategoriesController` does not exist yet.

- [ ] **Step 5: Implement ItemCategoriesController**

Create `src/MSG.BlazorApp.Api/Controllers/ItemCategoriesController.cs`:
```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;

namespace MSG.BlazorApp.Api.Controllers;

[ApiController]
[Route("api/item-categories")]
public class ItemCategoriesController : ControllerBase
{
    private readonly IItemCategoryService _itemCategoryService;

    public ItemCategoriesController(IItemCategoryService itemCategoryService)
    {
        _itemCategoryService = itemCategoryService;
    }

    [HttpGet]
    [Authorize(Policy = "Permission:ItemCategories.View")]
    public async Task<IActionResult> GetPaged([FromQuery] PagedItemCategoryRequest request, CancellationToken ct)
    {
        var result = await _itemCategoryService.GetPagedAsync(request, ct);
        return result.Success ? Ok(result.Data) : BadRequest(new { message = result.Message });
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "Permission:ItemCategories.View")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await _itemCategoryService.GetByIdAsync(id, ct);
        return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    [HttpPost]
    [Authorize(Policy = "Permission:ItemCategories.Add")]
    public async Task<IActionResult> Create([FromBody] CreateItemCategoryRequest request, CancellationToken ct)
    {
        var result = await _itemCategoryService.CreateAsync(request, ct);
        if (!result.Success || result.Data is null)
            return MapFailure(result.Message);

        return CreatedAtAction(nameof(GetById), new { id = result.Data.Id }, result.Data);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "Permission:ItemCategories.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateItemCategoryRequest request, CancellationToken ct)
    {
        if (id != request.Id)
            return BadRequest(new { message = "Route id and request Id must match." });

        var result = await _itemCategoryService.UpdateAsync(request, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Permission:ItemCategories.Delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _itemCategoryService.DeleteAsync(id, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    private IActionResult MapFailure(string? message) => message switch
    {
        "Access denied." => Forbid(),
        "Category not found." => NotFound(new { message }),
        "Cannot delete a category that has related items." => Conflict(new { message }),
        _ => BadRequest(new { message })
    };
}
```

- [ ] **Step 6: Run tests to verify they pass**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~ItemCategoriesControllerTests"`
Expected: `Passed! - Failed: 0, Passed: 11`

- [ ] **Step 7: Write the failing pipeline validation test**

Create `tests/MSG.BlazorApp.Tests/Api/ItemCategoriesValidationTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Api.Controllers;
using MSG.BlazorApp.Api.Extensions;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Api.Settings;
using MSG.BlazorApp.Application.Extensions;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Authorization;

namespace MSG.BlazorApp.Tests.Api;

public class ItemCategoriesValidationTests : IAsyncLifetime
{
    private static readonly Dictionary<string, string?> TestConfig = new()
    {
        ["Jwt:Issuer"] = "test-issuer",
        ["Jwt:Audience"] = "test-audience",
        ["Jwt:SigningKey"] = "this-is-a-test-signing-key-with-at-least-32-bytes",
        ["Jwt:AccessTokenExpiryMinutes"] = "60"
    };

    private IHost _host = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _host = await new HostBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(TestConfig));
                webBuilder.ConfigureServices((context, services) =>
                {
                    services.AddApplicationServices();
                    services.AddApiServices(context.Configuration);
                    services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
                    services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
                    services.AddSingleton(new Mock<IItemCategoryService>().Object);
                    services.AddControllers().AddApplicationPart(typeof(ItemCategoriesController).Assembly);
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                });
            })
            .StartAsync();

        _client = _host.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _host.StopAsync();
        _host.Dispose();
    }

    [Fact]
    public async Task Create_ReturnsBadRequest_WhenNameIsEmpty()
    {
        var tokenService = new JwtTokenService(Options.Create(new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            SigningKey = "this-is-a-test-signing-key-with-at-least-32-bytes",
            AccessTokenExpiryMinutes = 60
        }));
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };
        var (accessToken, _) = tokenService.GenerateToken(
            user, new[] { "Admin" }, new[] { "ItemCategories.Add" });

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var response = await _client.PostAsJsonAsync(
            "/api/item-categories", new CreateItemCategoryRequest { Name = "" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
```
Note this bare host does **not** call `AddInfrastructureServices` — it registers `PermissionPolicyProvider`/`PermissionAuthorizationHandler` directly (they have no database dependency, per Task 1) and a loose `Mock<IItemCategoryService>` just to satisfy the controller's constructor. `CreateItemCategoryRequestValidator`'s async uniqueness check is guarded by `.When(x => !string.IsNullOrWhiteSpace(x.Name))`, so an empty `Name` never reaches `NameExistsAsync` — the mock's un-configured method is never called.

- [ ] **Step 8: Run test to verify it fails**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~ItemCategoriesValidationTests"`
Expected: **FAIL** — without `AddFluentValidationAutoValidation()` wired (if Step 2 were skipped) the request would return `201 Created` instead of `400`. Since Step 2 already wired it, this should actually pass already — if it does, skip to Step 9; if the request instead returns `401`/`403`/`500`, investigate the auth/policy wiring in `ConfigureServices` before proceeding (this indicates the token's claims or the policy provider registration doesn't line up, not a validation problem).

- [ ] **Step 9: Run test to verify it passes**

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx" --filter "FullyQualifiedName~ItemCategoriesValidationTests"`
Expected: `Passed! - Failed: 0, Passed: 1`

- [ ] **Step 10: Full solution build and test suite**

Run: `dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: `Build succeeded.`

Run: `dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"`
Expected: all tests pass, including every test added across Tasks 1–5.

- [ ] **Step 11: Commit**

```bash
git add src/MSG.BlazorApp.Api/MSG.BlazorApp.Api.csproj src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs src/MSG.BlazorApp.Api/Controllers/ItemCategoriesController.cs tests/MSG.BlazorApp.Tests/Api/ItemCategoriesControllerTests.cs tests/MSG.BlazorApp.Tests/Api/ItemCategoriesValidationTests.cs
git commit -m "feat(api): add ItemCategoriesController with automatic FluentValidation"
```

- [ ] **Step 12: Manual smoke test (run once locally, not part of the automated suite)**

Ensure the local Postgres instance is running, then:
```powershell
dotnet run --project "G:\Development\Personal\Projects\MSG.BlazorApp\src\MSG.BlazorApp.Api"
```
In another terminal, log in as the seeded admin and exercise the new endpoints (Admin gets every permission, so this proves the whole chain — login embeds Permission claims, controller policies accept them, validation runs, CRUD works):
```powershell
$login = curl.exe -s https://localhost:7201/api/auth/login --insecure `
  -H "Content-Type: application/json" `
  -d '{"email":"admin@msgapp.com","password":"Admin@123456"}' | ConvertFrom-Json
$token = $login.accessToken

# List (expect 200)
curl.exe -i https://localhost:7201/api/item-categories --insecure -H "Authorization: Bearer $token"

# Create (expect 201 with Location header)
curl.exe -i https://localhost:7201/api/item-categories --insecure -H "Authorization: Bearer $token" `
  -H "Content-Type: application/json" -d '{"name":"Smoke Test Category"}'

# Create with invalid body (expect 400 with validation errors)
curl.exe -i https://localhost:7201/api/item-categories --insecure -H "Authorization: Bearer $token" `
  -H "Content-Type: application/json" -d '{"name":""}'
```
Report the three response statuses/bodies before considering this plan complete, per this project's "test/build after every feature" rule. Afterward, delete the "Smoke Test Category" row it created (via a `DELETE /api/item-categories/{id}` call, or directly in the database) so it doesn't linger in the local dev database.

## Follow-up Work (Not in This Plan)

- Image upload endpoint for `ItemCategories`.
- A structured error-code enum on `ServiceResult`, replacing message-string matching for HTTP status mapping.
- Applying the same controller pattern to other resources (Items, Currencies, Users, etc.).
