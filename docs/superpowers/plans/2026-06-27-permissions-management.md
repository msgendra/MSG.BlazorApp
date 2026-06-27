# Role Permissions Management — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a dynamic, claim-based permission system where each non-Admin role can be granted or revoked View/Add/Edit/Delete access per feature, enforced at both Blazor UI and service layers, managed through an Admin-only Permissions page.

**Architecture:** Features are string constants in `AppFeatures` (Contracts layer). Assignments are stored in a `FeaturePermissions` table — one row per role/feature with 4 bool columns. At login, `ApplicationUserClaimsPrincipalFactory` loads assignments and stamps `"Permission"` claims on the `ClaimsPrincipal`. A `PermissionPolicyProvider` handles `[Authorize(Policy = "Permission:Feature.Action")]` dynamically at runtime without pre-registering every policy.

**Tech Stack:** .NET 10, ASP.NET Core Identity, EF Core + PostgreSQL, MudBlazor 9.x, Blazor Server (InteractiveServer render mode), FluentAssertions + Moq for tests.

## Global Constraints

- No global render mode — every new Blazor page uses `@rendermode @(new InteractiveServerRenderMode())`
- All services use `IDbContextFactory<AppDbContext>` — never inject `AppDbContext` directly into services
- All services return `ServiceResult<T>` or `ServiceResult` — no exceptions exposed to UI
- Table name: `FeaturePermissions` (no AspNet prefix)
- Unique constraint on `(RoleId, Feature)` in `FeaturePermissions`
- Admin role always gets all permissions via claims factory short-circuit — no DB rows for Admin
- Re-login required for permission changes to take effect
- All user-facing strings go in both `SharedResource.resx` (Spanish, default) and `SharedResource.en-US.resx`
- Build: `dotnet build MSG.BlazorApp.slnx`
- Test: `dotnet test MSG.BlazorApp.slnx`
- Migration: `dotnet ef migrations add <Name> --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`
- Database update: `dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`

---

## File Map

### New Files
| File | Responsibility |
|---|---|
| `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs` | Static feature + action constants; `Groups` for UI grouping; `Permission()` builder |
| `src/MSG.BlazorApp.Contracts/DTOs/Permissions/FeaturePermissionDto.cs` | Read model for one role/feature row |
| `src/MSG.BlazorApp.Contracts/DTOs/Permissions/SaveRolePermissionsRequest.cs` | Write request: RoleId + all feature rows |
| `src/MSG.BlazorApp.Contracts/DTOs/Roles/RoleDto.cs` | Id, Name, Description |
| `src/MSG.BlazorApp.Domain/Entities/FeaturePermission.cs` | EF entity; extends AuditableEntity |
| `src/MSG.BlazorApp.Application/Interfaces/IPermissionService.cs` | GetRolePermissionsAsync, SaveRolePermissionsAsync |
| `src/MSG.BlazorApp.Infrastructure/Services/PermissionService.cs` | EF Core implementation using IDbContextFactory |
| `src/MSG.BlazorApp.Web/Authorization/PermissionRequirement.cs` | IAuthorizationRequirement record |
| `src/MSG.BlazorApp.Web/Authorization/PermissionAuthorizationHandler.cs` | AuthorizationHandler<PermissionRequirement> |
| `src/MSG.BlazorApp.Web/Authorization/PermissionPolicyProvider.cs` | Handles "Permission:" prefix policies dynamically |
| `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionList.razor` | Page shell — loads roles, renders MudTabs per role |
| `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionList.razor.cs` | Code-behind — role loading, dirty-guard tab change |
| `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionRolePanel.razor` | Tab panel — feature matrix, per-row checkboxes |
| `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionRolePanel.razor.cs` | Code-behind — load/save, mutable row state |
| `tests/MSG.BlazorApp.Tests/Services/PermissionServiceTests.cs` | Unit tests for PermissionService |
| `tests/MSG.BlazorApp.Tests/Authorization/PermissionAuthorizationHandlerTests.cs` | Unit tests for handler |

### Modified Files
| File | Change |
|---|---|
| `src/MSG.BlazorApp.Application/Interfaces/ICurrentUserService.cs` | Add `IsAdmin`, `HasPermission(string)` |
| `src/MSG.BlazorApp.Infrastructure/Services/CurrentUserService.cs` | Implement `IsAdmin`, `HasPermission(string)` |
| `src/MSG.BlazorApp.Application/Interfaces/IRoleService.cs` | Add `GetManageableRolesAsync()` |
| `src/MSG.BlazorApp.Infrastructure/Services/RoleService.cs` | Implement `GetManageableRolesAsync()` |
| `src/MSG.BlazorApp.Domain/Entities/ApplicationRole.cs` | Add `FeaturePermissions` nav collection |
| `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs` | Add `DbSet<FeaturePermission>` + EF config block |
| `src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs` | Seed default permissions for Manager + User |
| `src/MSG.BlazorApp.Infrastructure/Services/ApplicationUserClaimsPrincipalFactory.cs` | Inject IDbContextFactory, load permission claims at login |
| `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` | Register IPermissionService |
| `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs` | Add permission guards on Create, Update, Delete |
| `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs` | Register PermissionPolicyProvider + PermissionAuthorizationHandler |
| `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor` | Add Permissions nav link inside Settings group |
| `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor` | Change page @attribute to permission policy + AuthorizeView on action buttons |
| `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` | Add all Permissions.* keys (Spanish) |
| `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx` | Add all Permissions.* keys (English) |
| `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs` | Update ICurrentUserService mock to stub HasPermission + IsAdmin |

---

## Task 1: Create Branch + Contracts Layer

**Files:**
- Create branch `feature/permissions-management`
- Create: `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs`
- Create: `src/MSG.BlazorApp.Contracts/DTOs/Permissions/FeaturePermissionDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/DTOs/Permissions/SaveRolePermissionsRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/DTOs/Roles/RoleDto.cs`
- Modify: `src/MSG.BlazorApp.Application/Interfaces/ICurrentUserService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/CurrentUserService.cs`

**Interfaces:**
- Produces: `AppFeatures.Permission(feature, action)` → `"ItemCategories.View"`
- Produces: `AppFeatures.Groups` → `Dictionary<string, string[]>` for UI grouping
- Produces: `AppFeatures.All` → `IReadOnlyList<string>` for seeding + validation
- Produces: `AppFeatures.Actions.All` → `IReadOnlyList<string>` = `["View","Add","Edit","Delete"]`
- Produces: `ICurrentUserService.IsAdmin` and `ICurrentUserService.HasPermission(string)`

- [ ] **Step 1: Create the feature branch**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" checkout -b feature/permissions-management
```

- [ ] **Step 2: Create `AppFeatures.cs`**

File: `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs`

```csharp
namespace MSG.BlazorApp.Contracts.Permissions;

public static class AppFeatures
{
    public const string ItemCategories = "ItemCategories";
    public const string Users          = "Users";
    public const string Roles          = "Roles";
    public const string AuditLog       = "AuditLog";
    public const string BackgroundJobs = "BackgroundJobs";

    public static class Actions
    {
        public const string View   = "View";
        public const string Add    = "Add";
        public const string Edit   = "Edit";
        public const string Delete = "Delete";

        public static readonly IReadOnlyList<string> All = [View, Add, Edit, Delete];
    }

    public static readonly IReadOnlyDictionary<string, string[]> Groups =
        new Dictionary<string, string[]>
        {
            ["Catalog"] = [ItemCategories],
            ["Admin"]   = [Users, Roles, AuditLog, BackgroundJobs]
        };

    public static readonly IReadOnlyList<string> All =
        Groups.Values.SelectMany(v => v).ToList();

    public static string Permission(string feature, string action) => $"{feature}.{action}";
}
```

- [ ] **Step 3: Create `FeaturePermissionDto.cs`**

File: `src/MSG.BlazorApp.Contracts/DTOs/Permissions/FeaturePermissionDto.cs`

```csharp
namespace MSG.BlazorApp.Contracts.Permissions;

public record FeaturePermissionDto(
    string Feature,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete
);
```

- [ ] **Step 4: Create `SaveRolePermissionsRequest.cs`**

File: `src/MSG.BlazorApp.Contracts/DTOs/Permissions/SaveRolePermissionsRequest.cs`

```csharp
namespace MSG.BlazorApp.Contracts.Permissions;

public record SaveRolePermissionsRequest(
    string RoleId,
    List<FeaturePermissionDto> Permissions
);
```

- [ ] **Step 5: Create `RoleDto.cs`**

File: `src/MSG.BlazorApp.Contracts/DTOs/Roles/RoleDto.cs`

```csharp
namespace MSG.BlazorApp.Contracts.Roles;

public record RoleDto(string Id, string Name, string? Description);
```

- [ ] **Step 6: Extend `ICurrentUserService`**

Full replacement of `src/MSG.BlazorApp.Application/Interfaces/ICurrentUserService.cs`:

```csharp
namespace MSG.BlazorApp.Application.Interfaces;

public interface ICurrentUserService
{
    string? UserId { get; }
    string? UserName { get; }
    bool IsAuthenticated { get; }
    bool IsAdmin { get; }
    bool HasPermission(string permission);
}
```

- [ ] **Step 7: Implement the new members in `CurrentUserService`**

Full replacement of `src/MSG.BlazorApp.Infrastructure/Services/CurrentUserService.cs`:

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public string? UserId =>
        User?.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? UserName =>
        User?.FindFirstValue(ClaimTypes.Name);

    public bool IsAuthenticated =>
        User?.Identity?.IsAuthenticated == true;

    public bool IsAdmin =>
        User?.IsInRole("Admin") == true;

    public bool HasPermission(string permission) =>
        User?.HasClaim("Permission", permission) == true;
}
```

- [ ] **Step 8: Build to confirm no compile errors**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 9: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Contracts/DTOs/Permissions/FeaturePermissionDto.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Contracts/DTOs/Permissions/SaveRolePermissionsRequest.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Contracts/DTOs/Roles/RoleDto.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Application/Interfaces/ICurrentUserService.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Services/CurrentUserService.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): add AppFeatures registry, permission DTOs, and extend ICurrentUserService"
```

---

## Task 2: Domain Entity + EF Migration + AppDbContext

**Files:**
- Create: `src/MSG.BlazorApp.Domain/Entities/FeaturePermission.cs`
- Modify: `src/MSG.BlazorApp.Domain/Entities/ApplicationRole.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`

**Interfaces:**
- Consumes: `AuditableEntity` from `MSG.BlazorApp.Domain.Common`
- Produces: `AppDbContext.FeaturePermissions` DbSet

- [ ] **Step 1: Create `FeaturePermission.cs`**

File: `src/MSG.BlazorApp.Domain/Entities/FeaturePermission.cs`

```csharp
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class FeaturePermission : AuditableEntity
{
    public int Id { get; set; }
    public string RoleId { get; set; } = string.Empty;
    public string Feature { get; set; } = string.Empty;
    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }

    public ApplicationRole Role { get; set; } = default!;
}
```

- [ ] **Step 2: Add nav collection to `ApplicationRole`**

Full replacement of `src/MSG.BlazorApp.Domain/Entities/ApplicationRole.cs`:

```csharp
using Microsoft.AspNetCore.Identity;

namespace MSG.BlazorApp.Domain.Entities;

public class ApplicationRole : IdentityRole
{
    public ApplicationRole() { }
    public ApplicationRole(string roleName) : base(roleName) { }

    public string? Description { get; set; }
    public ICollection<FeaturePermission> FeaturePermissions { get; set; } = [];
}
```

- [ ] **Step 3: Add `DbSet` and EF config to `AppDbContext`**

In `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`, add the DbSet property after the existing `ItemCategories` property:

```csharp
public DbSet<FeaturePermission> FeaturePermissions => Set<FeaturePermission>();
```

Then inside `OnModelCreating`, after the `builder.Entity<ItemCategory>().ToTable("ItemCategories");` line, add:

```csharp
builder.Entity<FeaturePermission>(e =>
{
    e.ToTable("FeaturePermissions");
    e.HasKey(fp => fp.Id);
    e.HasIndex(fp => new { fp.RoleId, fp.Feature }).IsUnique();
    e.Property(fp => fp.Feature).HasMaxLength(100).IsRequired();
    e.Property(fp => fp.RoleId).HasMaxLength(450).IsRequired();
    e.HasOne(fp => fp.Role)
        .WithMany(r => r.FeaturePermissions)
        .HasForeignKey(fp => fp.RoleId)
        .OnDelete(DeleteBehavior.Cascade);
});
```

- [ ] **Step 4: Build to catch any EF model errors**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Add EF migration**

```powershell
dotnet ef migrations add AddFeaturePermissions --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

Expected: Migration file created in `src/MSG.BlazorApp.Infrastructure/Migrations/`.

- [ ] **Step 6: Apply migration to database**

```powershell
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

Expected: Database updated. `FeaturePermissions` table created.

- [ ] **Step 7: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Domain/Entities/FeaturePermission.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Domain/Entities/ApplicationRole.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Migrations/
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): add FeaturePermission entity and EF migration"
```

---

## Task 3: Seed Default Permissions

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs`

**Interfaces:**
- Consumes: `AppFeatures.All`, `AppFeatures.Groups`
- Consumes: `AppDbContext.FeaturePermissions`

- [ ] **Step 1: Add seeding method to `SeedDataService`**

Add the following private method and call inside `SeedAsync()` (after `SeedAdminUserAsync()`). Full updated `SeedDataService.cs`:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Persistence;

public class SeedDataService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SeedDataService> _logger;
    private readonly AppDbContext _db;

    private static readonly string[] Roles = ["Admin", "Manager", "User"];

    // Default permissions per non-Admin role: (view, add, edit, delete)
    private static readonly Dictionary<string, (bool view, bool add, bool edit, bool delete)> DefaultPermissions = new()
    {
        ["Manager"] = (true, true, true, false),
        ["User"]    = (true, false, false, false),
    };

    public SeedDataService(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IConfiguration configuration,
        ILogger<SeedDataService> logger,
        AppDbContext db)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _configuration = configuration;
        _logger = logger;
        _db = db;
    }

    public async Task SeedAsync()
    {
        _db.AuditingEnabled = false;
        try
        {
            await SeedRolesAsync();
            await SeedAdminUserAsync();
            await SeedDefaultPermissionsAsync();
        }
        finally
        {
            _db.AuditingEnabled = true;
        }
    }

    private async Task SeedRolesAsync()
    {
        foreach (var roleName in Roles)
        {
            if (!await _roleManager.RoleExistsAsync(roleName))
            {
                var result = await _roleManager.CreateAsync(new ApplicationRole(roleName));
                if (result.Succeeded)
                    _logger.LogInformation("Created role {Role}", roleName);
                else
                    _logger.LogError("Failed to create role {Role}: {Errors}", roleName,
                        string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    private async Task SeedAdminUserAsync()
    {
        var email = _configuration["Seed:AdminEmail"] ?? "admin@msgapp.com";
        var password = _configuration["Seed:AdminPassword"] ?? "Admin@123456";

        if (await _userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "System",
            LastName = "Admin",
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "Admin");
            _logger.LogInformation("Seeded admin user {Email}", email);
        }
        else
        {
            _logger.LogError("Failed to seed admin user: {Errors}",
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }

    private async Task SeedDefaultPermissionsAsync()
    {
        foreach (var (roleName, defaults) in DefaultPermissions)
        {
            var role = await _roleManager.FindByNameAsync(roleName);
            if (role is null) continue;

            foreach (var feature in AppFeatures.All)
            {
                var exists = await _db.FeaturePermissions
                    .AnyAsync(fp => fp.RoleId == role.Id && fp.Feature == feature);

                if (exists) continue;

                _db.FeaturePermissions.Add(new FeaturePermission
                {
                    RoleId = role.Id,
                    Feature = feature,
                    CanView   = defaults.view,
                    CanAdd    = defaults.add,
                    CanEdit   = defaults.edit,
                    CanDelete = defaults.delete
                });
            }
        }

        await _db.SaveChangesAsync();
        _logger.LogInformation("Seeded default feature permissions");
    }
}
```

- [ ] **Step 2: Build**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 3: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): seed default feature permissions for Manager and User roles"
```

---

## Task 4: IPermissionService + PermissionService + DI + Tests

**Files:**
- Create: `src/MSG.BlazorApp.Application/Interfaces/IPermissionService.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Services/PermissionService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Create: `tests/MSG.BlazorApp.Tests/Services/PermissionServiceTests.cs`

**Interfaces:**
- Consumes: `ICurrentUserService.IsAdmin`, `AppFeatures.All`, `AppDbContext.FeaturePermissions`
- Produces: `IPermissionService.GetRolePermissionsAsync(roleId)` → `ServiceResult<List<FeaturePermissionDto>>`
- Produces: `IPermissionService.SaveRolePermissionsAsync(request)` → `ServiceResult`

- [ ] **Step 1: Write the failing tests first**

Create `tests/MSG.BlazorApp.Tests/Services/PermissionServiceTests.cs`:

```csharp
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class PermissionServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly Mock<ICurrentUserService> _currentUser;
    private readonly PermissionService _sut;

    public PermissionServiceTests()
    {
        _currentUser = new Mock<ICurrentUserService>();
        _currentUser.Setup(s => s.UserId).Returns("test-user-id");
        _currentUser.Setup(s => s.IsAdmin).Returns(true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, _currentUser.Object);
        _sut = new PermissionService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object);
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

    private async Task<ApplicationRole> SeedRoleAsync(string name)
    {
        var role = new ApplicationRole(name) { Id = Guid.NewGuid().ToString() };
        _db.Roles.Add(role);
        await _db.SaveChangesAsync();
        return role;
    }

    // ── GetRolePermissionsAsync ──────────────────────────────────────────────

    [Fact]
    public async Task GetRolePermissionsAsync_ReturnsAllFeaturesWithDefaults_WhenNoRowsExist()
    {
        var role = await SeedRoleAsync("Manager");

        var result = await _sut.GetRolePermissionsAsync(role.Id);

        result.Success.Should().BeTrue();
        result.Data!.Should().HaveCount(AppFeatures.All.Count);
        result.Data.Should().OnlyContain(p =>
            !p.CanView && !p.CanAdd && !p.CanEdit && !p.CanDelete);
    }

    [Fact]
    public async Task GetRolePermissionsAsync_ReturnsStoredValues_WhenRowsExist()
    {
        var role = await SeedRoleAsync("Manager");
        _db.FeaturePermissions.Add(new FeaturePermission
        {
            RoleId = role.Id, Feature = AppFeatures.ItemCategories,
            CanView = true, CanAdd = true, CanEdit = false, CanDelete = false
        });
        await _db.SaveChangesAsync();

        var result = await _sut.GetRolePermissionsAsync(role.Id);

        result.Success.Should().BeTrue();
        var row = result.Data!.Single(p => p.Feature == AppFeatures.ItemCategories);
        row.CanView.Should().BeTrue();
        row.CanAdd.Should().BeTrue();
        row.CanEdit.Should().BeFalse();
        row.CanDelete.Should().BeFalse();
    }

    [Fact]
    public async Task GetRolePermissionsAsync_ReturnsFalseDefaults_ForFeaturesWithNoRow()
    {
        var role = await SeedRoleAsync("User");
        _db.FeaturePermissions.Add(new FeaturePermission
        {
            RoleId = role.Id, Feature = AppFeatures.Users,
            CanView = true, CanAdd = false, CanEdit = false, CanDelete = false
        });
        await _db.SaveChangesAsync();

        var result = await _sut.GetRolePermissionsAsync(role.Id);

        result.Success.Should().BeTrue();
        result.Data!.Should().HaveCount(AppFeatures.All.Count);
        var noRow = result.Data!.Single(p => p.Feature == AppFeatures.ItemCategories);
        noRow.CanView.Should().BeFalse();
    }

    // ── SaveRolePermissionsAsync ─────────────────────────────────────────────

    [Fact]
    public async Task SaveRolePermissionsAsync_InsertsRows_WhenNoneExist()
    {
        var role = await SeedRoleAsync("Manager");
        var request = new SaveRolePermissionsRequest(
            role.Id,
            AppFeatures.All.Select(f => new FeaturePermissionDto(f, true, true, false, false)).ToList());

        var result = await _sut.SaveRolePermissionsAsync(request);

        result.Success.Should().BeTrue();
        var saved = await _db.FeaturePermissions.Where(fp => fp.RoleId == role.Id).ToListAsync();
        saved.Should().HaveCount(AppFeatures.All.Count);
        saved.Should().OnlyContain(fp => fp.CanView && fp.CanAdd && !fp.CanEdit && !fp.CanDelete);
    }

    [Fact]
    public async Task SaveRolePermissionsAsync_ReplacesExistingRows()
    {
        var role = await SeedRoleAsync("User");
        _db.FeaturePermissions.Add(new FeaturePermission
        {
            RoleId = role.Id, Feature = AppFeatures.ItemCategories,
            CanView = true, CanAdd = true, CanEdit = true, CanDelete = true
        });
        await _db.SaveChangesAsync();

        var request = new SaveRolePermissionsRequest(
            role.Id,
            AppFeatures.All.Select(f => new FeaturePermissionDto(f, false, false, false, false)).ToList());

        var result = await _sut.SaveRolePermissionsAsync(request);

        result.Success.Should().BeTrue();
        var saved = await _db.FeaturePermissions
            .Where(fp => fp.RoleId == role.Id && fp.Feature == AppFeatures.ItemCategories)
            .SingleAsync();
        saved.CanView.Should().BeFalse();
    }

    [Fact]
    public async Task SaveRolePermissionsAsync_ReturnsFail_WhenCallerIsNotAdmin()
    {
        _currentUser.Setup(s => s.IsAdmin).Returns(false);
        var role = await SeedRoleAsync("User");
        var request = new SaveRolePermissionsRequest(
            role.Id,
            AppFeatures.All.Select(f => new FeaturePermissionDto(f, true, false, false, false)).ToList());

        var result = await _sut.SaveRolePermissionsAsync(request);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task SaveRolePermissionsAsync_ReturnsFail_WhenFeatureNameIsInvalid()
    {
        var role = await SeedRoleAsync("Manager");
        var request = new SaveRolePermissionsRequest(
            role.Id,
            [new FeaturePermissionDto("NonExistentFeature", true, false, false, false)]);

        var result = await _sut.SaveRolePermissionsAsync(request);

        result.Success.Should().BeFalse();
    }
}
```

- [ ] **Step 2: Run tests — expect compile failure (PermissionService not yet created)**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: Build error — `PermissionService` not found.

- [ ] **Step 3: Create `IPermissionService.cs`**

File: `src/MSG.BlazorApp.Application/Interfaces/IPermissionService.cs`

```csharp
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Permissions;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IPermissionService
{
    Task<ServiceResult<List<FeaturePermissionDto>>> GetRolePermissionsAsync(
        string roleId, CancellationToken ct = default);

    Task<ServiceResult> SaveRolePermissionsAsync(
        SaveRolePermissionsRequest request, CancellationToken ct = default);
}
```

- [ ] **Step 4: Create `PermissionService.cs`**

File: `src/MSG.BlazorApp.Infrastructure/Services/PermissionService.cs`

```csharp
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class PermissionService : IPermissionService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;

    public PermissionService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
    }

    public async Task<ServiceResult<List<FeaturePermissionDto>>> GetRolePermissionsAsync(
        string roleId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var existing = await db.FeaturePermissions
                .AsNoTracking()
                .Where(fp => fp.RoleId == roleId)
                .ToDictionaryAsync(fp => fp.Feature, ct);

            var result = AppFeatures.All
                .Select(feature => existing.TryGetValue(feature, out var fp)
                    ? new FeaturePermissionDto(feature, fp.CanView, fp.CanAdd, fp.CanEdit, fp.CanDelete)
                    : new FeaturePermissionDto(feature, false, false, false, false))
                .ToList();

            return ServiceResult<List<FeaturePermissionDto>>.Ok(result);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult<List<FeaturePermissionDto>>.Fail(ex.Message); }
    }

    public async Task<ServiceResult> SaveRolePermissionsAsync(
        SaveRolePermissionsRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.IsAdmin)
            return ServiceResult.Fail("Access denied.");

        var invalidFeatures = request.Permissions
            .Select(p => p.Feature)
            .Except(AppFeatures.All)
            .ToList();

        if (invalidFeatures.Count > 0)
            return ServiceResult.Fail($"Unknown features: {string.Join(", ", invalidFeatures)}");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var existing = await db.FeaturePermissions
                .Where(fp => fp.RoleId == request.RoleId)
                .ToListAsync(ct);
            db.FeaturePermissions.RemoveRange(existing);

            db.FeaturePermissions.AddRange(request.Permissions.Select(p => new FeaturePermission
            {
                RoleId    = request.RoleId,
                Feature   = p.Feature,
                CanView   = p.CanView,
                CanAdd    = p.CanAdd,
                CanEdit   = p.CanEdit,
                CanDelete = p.CanDelete
            }));

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult.Fail(ex.Message); }
    }
}
```

- [ ] **Step 5: Register `IPermissionService` in DI**

In `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, add after the `IItemCategoryService` line:

```csharp
services.AddScoped<IPermissionService, PermissionService>();
```

- [ ] **Step 6: Run tests — all PermissionServiceTests should pass**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All PermissionServiceTests pass.

- [ ] **Step 7: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Application/Interfaces/IPermissionService.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Services/PermissionService.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add tests/MSG.BlazorApp.Tests/Services/PermissionServiceTests.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): add IPermissionService, PermissionService, and unit tests"
```

---

## Task 5: IRoleService Extension + GetManageableRolesAsync

**Files:**
- Modify: `src/MSG.BlazorApp.Application/Interfaces/IRoleService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/RoleService.cs`

**Interfaces:**
- Produces: `IRoleService.GetManageableRolesAsync()` → `ServiceResult<List<RoleDto>>` (excludes Admin)

- [ ] **Step 1: Add `GetManageableRolesAsync` to `IRoleService`**

Full replacement of `src/MSG.BlazorApp.Application/Interfaces/IRoleService.cs`:

```csharp
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Roles;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IRoleService
{
    Task<ServiceResult<List<string>>> GetAllRoleNamesAsync();
    Task<ServiceResult<List<RoleDto>>> GetManageableRolesAsync(CancellationToken ct = default);
}
```

- [ ] **Step 2: Implement `GetManageableRolesAsync` in `RoleService`**

Full replacement of `src/MSG.BlazorApp.Infrastructure/Services/RoleService.cs`:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Roles;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class RoleService : IRoleService
{
    private readonly RoleManager<ApplicationRole> _roleManager;

    public RoleService(RoleManager<ApplicationRole> roleManager)
    {
        _roleManager = roleManager;
    }

    public async Task<ServiceResult<List<string>>> GetAllRoleNamesAsync()
    {
        var roles = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
        return ServiceResult<List<string>>.Ok(roles);
    }

    public async Task<ServiceResult<List<RoleDto>>> GetManageableRolesAsync(CancellationToken ct = default)
    {
        var roles = await _roleManager.Roles
            .Where(r => r.NormalizedName != "ADMIN")
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto(r.Id, r.Name!, r.Description))
            .ToListAsync(ct);

        return ServiceResult<List<RoleDto>>.Ok(roles);
    }
}
```

- [ ] **Step 3: Build**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Application/Interfaces/IRoleService.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Services/RoleService.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): add IRoleService.GetManageableRolesAsync"
```

---

## Task 6: Authorization Infrastructure + Claims Factory

**Files:**
- Create: `src/MSG.BlazorApp.Web/Authorization/PermissionRequirement.cs`
- Create: `src/MSG.BlazorApp.Web/Authorization/PermissionAuthorizationHandler.cs`
- Create: `src/MSG.BlazorApp.Web/Authorization/PermissionPolicyProvider.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ApplicationUserClaimsPrincipalFactory.cs`
- Modify: `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`
- Create: `tests/MSG.BlazorApp.Tests/Authorization/PermissionAuthorizationHandlerTests.cs`

**Interfaces:**
- Produces: `[Authorize(Policy = "Permission:ItemCategories.View")]` works on Blazor pages
- Produces: `<AuthorizeView Policy="Permission:ItemCategories.Add">` works in razor markup
- Consumes: `IDbContextFactory<AppDbContext>` (injected into claims factory for permission loading)

- [ ] **Step 1: Write handler tests first**

Create `tests/MSG.BlazorApp.Tests/Authorization/PermissionAuthorizationHandlerTests.cs`:

```csharp
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Web.Authorization;

namespace MSG.BlazorApp.Tests.Authorization;

public class PermissionAuthorizationHandlerTests
{
    private readonly PermissionAuthorizationHandler _handler = new();

    private static AuthorizationHandlerContext CreateContext(
        string permission, params (string type, string value)[] claims)
    {
        var claimsList = claims.Select(c => new Claim(c.type, c.value)).ToList();
        var identity = new ClaimsIdentity(claimsList, "Test");
        var principal = new ClaimsPrincipal(identity);
        var requirement = new PermissionRequirement(permission);
        return new AuthorizationHandlerContext([requirement], principal, null);
    }

    [Fact]
    public async Task HandleRequirementAsync_Succeeds_WhenMatchingPermissionClaimPresent()
    {
        var ctx = CreateContext(
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.View),
            ("Permission", "ItemCategories.View"));

        await _handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task HandleRequirementAsync_Fails_WhenNoPermissionClaims()
    {
        var ctx = CreateContext(
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Delete));

        await _handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_Fails_WhenDifferentPermissionPresent()
    {
        var ctx = CreateContext(
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Delete),
            ("Permission", "ItemCategories.View"));

        await _handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_Succeeds_WhenMultipleClaimsAndOneMatches()
    {
        var ctx = CreateContext(
            AppFeatures.Permission(AppFeatures.Users, AppFeatures.Actions.Edit),
            ("Permission", "ItemCategories.View"),
            ("Permission", "Users.Edit"),
            ("Permission", "Users.View"));

        await _handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeTrue();
    }
}
```

- [ ] **Step 2: Run tests — expect compile failure**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: Build error — `PermissionRequirement` and `PermissionAuthorizationHandler` not found.

- [ ] **Step 3: Create `PermissionRequirement.cs`**

File: `src/MSG.BlazorApp.Web/Authorization/PermissionRequirement.cs`

```csharp
using Microsoft.AspNetCore.Authorization;

namespace MSG.BlazorApp.Web.Authorization;

public record PermissionRequirement(string Permission) : IAuthorizationRequirement;
```

- [ ] **Step 4: Create `PermissionAuthorizationHandler.cs`**

File: `src/MSG.BlazorApp.Web/Authorization/PermissionAuthorizationHandler.cs`

```csharp
using Microsoft.AspNetCore.Authorization;

namespace MSG.BlazorApp.Web.Authorization;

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

- [ ] **Step 5: Run handler tests — all should pass**

```powershell
dotnet test MSG.BlazorApp.slnx --filter "PermissionAuthorizationHandlerTests"
```

Expected: All 4 handler tests pass.

- [ ] **Step 6: Create `PermissionPolicyProvider.cs`**

File: `src/MSG.BlazorApp.Web/Authorization/PermissionPolicyProvider.cs`

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace MSG.BlazorApp.Web.Authorization;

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

- [ ] **Step 7: Extend `ApplicationUserClaimsPrincipalFactory` to load permission claims**

Full replacement of `src/MSG.BlazorApp.Infrastructure/Services/ApplicationUserClaimsPrincipalFactory.cs`:

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ApplicationUserClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    public ApplicationUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor,
        IDbContextFactory<AppDbContext> dbFactory)
        : base(userManager, roleManager, optionsAccessor)
    {
        _dbFactory = dbFactory;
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

        if (roleNames.Any(r => r.Equals("Admin", StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var (_, features) in AppFeatures.Groups)
                foreach (var feature in features)
                    foreach (var action in AppFeatures.Actions.All)
                        identity.AddClaim(new Claim("Permission", AppFeatures.Permission(feature, action)));
        }
        else
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var roleIds = await RoleManager.Roles
                .Where(r => roleNames.Contains(r.Name!))
                .Select(r => r.Id)
                .ToListAsync();

            var permissions = await db.FeaturePermissions
                .AsNoTracking()
                .Where(fp => roleIds.Contains(fp.RoleId))
                .ToListAsync();

            var granted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fp in permissions)
            {
                if (fp.CanView)   granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.View));
                if (fp.CanAdd)    granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Add));
                if (fp.CanEdit)   granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Edit));
                if (fp.CanDelete) granted.Add(AppFeatures.Permission(fp.Feature, AppFeatures.Actions.Delete));
            }

            foreach (var p in granted)
                identity.AddClaim(new Claim("Permission", p));
        }

        return identity;
    }
}
```

- [ ] **Step 8: Register auth infrastructure in `WebServiceExtensions`**

In `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`, add inside `AddWebServices` after `builder.Services.AddCascadingAuthenticationState();`:

```csharp
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
```

Also add the required using at the top of the file:

```csharp
using Microsoft.AspNetCore.Authorization;
using MSG.BlazorApp.Web.Authorization;
```

- [ ] **Step 9: Build**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 10: Run all tests**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All tests pass.

- [ ] **Step 11: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Authorization/PermissionRequirement.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Authorization/PermissionAuthorizationHandler.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Authorization/PermissionPolicyProvider.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Services/ApplicationUserClaimsPrincipalFactory.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add tests/MSG.BlazorApp.Tests/Authorization/PermissionAuthorizationHandlerTests.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): add authorization infrastructure and permission claims factory"
```

---

## Task 7: Localization Keys

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` (Spanish — default)
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx` (English)

- [ ] **Step 1: Add keys to `SharedResource.resx` (Spanish)**

Open `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` and add these `<data>` elements before the closing `</root>` tag:

```xml
  <data name="Nav.Permissions" xml:space="preserve">
    <value>Permisos</value>
  </data>
  <data name="Permissions.Title" xml:space="preserve">
    <value>Gestión de Permisos</value>
  </data>
  <data name="Permissions.SaveSuccess" xml:space="preserve">
    <value>Permisos guardados correctamente</value>
  </data>
  <data name="Permissions.SaveError" xml:space="preserve">
    <value>Error al guardar los permisos</value>
  </data>
  <data name="Permissions.Feature" xml:space="preserve">
    <value>Funcionalidad</value>
  </data>
  <data name="Permissions.CanView" xml:space="preserve">
    <value>Ver</value>
  </data>
  <data name="Permissions.CanAdd" xml:space="preserve">
    <value>Agregar</value>
  </data>
  <data name="Permissions.CanEdit" xml:space="preserve">
    <value>Editar</value>
  </data>
  <data name="Permissions.CanDelete" xml:space="preserve">
    <value>Eliminar</value>
  </data>
  <data name="Permissions.Catalog" xml:space="preserve">
    <value>Catálogo</value>
  </data>
  <data name="Permissions.Admin" xml:space="preserve">
    <value>Administración</value>
  </data>
  <data name="Permissions.DirtyConfirmTitle" xml:space="preserve">
    <value>Cambios sin guardar</value>
  </data>
  <data name="Permissions.DirtyConfirmMessage" xml:space="preserve">
    <value>Hay cambios sin guardar. ¿Desea descartarlos?</value>
  </data>
  <data name="Permissions.Feature.ItemCategories" xml:space="preserve">
    <value>Categorías de Ítems</value>
  </data>
  <data name="Permissions.Feature.Users" xml:space="preserve">
    <value>Usuarios</value>
  </data>
  <data name="Permissions.Feature.Roles" xml:space="preserve">
    <value>Roles</value>
  </data>
  <data name="Permissions.Feature.AuditLog" xml:space="preserve">
    <value>Registro de Auditoría</value>
  </data>
  <data name="Permissions.Feature.BackgroundJobs" xml:space="preserve">
    <value>Tareas en Segundo Plano</value>
  </data>
  <data name="Errors.AccessDenied" xml:space="preserve">
    <value>Acceso denegado</value>
  </data>
  <data name="Common.Discard" xml:space="preserve">
    <value>Descartar</value>
  </data>
```

- [ ] **Step 2: Add keys to `SharedResource.en-US.resx` (English)**

Open `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx` and add before `</root>`:

```xml
  <data name="Nav.Permissions" xml:space="preserve">
    <value>Permissions</value>
  </data>
  <data name="Permissions.Title" xml:space="preserve">
    <value>Permissions Management</value>
  </data>
  <data name="Permissions.SaveSuccess" xml:space="preserve">
    <value>Permissions saved successfully</value>
  </data>
  <data name="Permissions.SaveError" xml:space="preserve">
    <value>Failed to save permissions</value>
  </data>
  <data name="Permissions.Feature" xml:space="preserve">
    <value>Feature</value>
  </data>
  <data name="Permissions.CanView" xml:space="preserve">
    <value>View</value>
  </data>
  <data name="Permissions.CanAdd" xml:space="preserve">
    <value>Add</value>
  </data>
  <data name="Permissions.CanEdit" xml:space="preserve">
    <value>Edit</value>
  </data>
  <data name="Permissions.CanDelete" xml:space="preserve">
    <value>Delete</value>
  </data>
  <data name="Permissions.Catalog" xml:space="preserve">
    <value>Catalog</value>
  </data>
  <data name="Permissions.Admin" xml:space="preserve">
    <value>Administration</value>
  </data>
  <data name="Permissions.DirtyConfirmTitle" xml:space="preserve">
    <value>Unsaved Changes</value>
  </data>
  <data name="Permissions.DirtyConfirmMessage" xml:space="preserve">
    <value>There are unsaved changes. Do you want to discard them?</value>
  </data>
  <data name="Permissions.Feature.ItemCategories" xml:space="preserve">
    <value>Item Categories</value>
  </data>
  <data name="Permissions.Feature.Users" xml:space="preserve">
    <value>Users</value>
  </data>
  <data name="Permissions.Feature.Roles" xml:space="preserve">
    <value>Roles</value>
  </data>
  <data name="Permissions.Feature.AuditLog" xml:space="preserve">
    <value>Audit Log</value>
  </data>
  <data name="Permissions.Feature.BackgroundJobs" xml:space="preserve">
    <value>Background Jobs</value>
  </data>
  <data name="Errors.AccessDenied" xml:space="preserve">
    <value>Access denied</value>
  </data>
  <data name="Common.Discard" xml:space="preserve">
    <value>Discard</value>
  </data>
```

- [ ] **Step 3: Build**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): add localization keys for permissions management"
```

---

## Task 8: Service-Layer Enforcement on ItemCategoryService

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs`

**Interfaces:**
- Consumes: `ICurrentUserService.HasPermission(string)`, `AppFeatures.Permission()`
- Consumes: `IStringLocalizer<SharedResource>` for `L["Errors.AccessDenied"]`

- [ ] **Step 1: Update `ItemCategoryServiceTests` to stub permission checks**

In `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs`, update the constructor to add permission stubs so existing tests still pass (all operations are permitted by default in tests):

Find the `currentUser` mock setup block and replace it with:

```csharp
var currentUser = new Mock<ICurrentUserService>();
currentUser.Setup(s => s.UserId).Returns("test-user-id");
currentUser.Setup(s => s.IsAdmin).Returns(false);
currentUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(true);
```

Also update the `ItemCategoryService` constructor call — it now takes `ICurrentUserService` too. Update `_sut` initialization to match the new constructor signature (see Step 3 below).

- [ ] **Step 2: Add permission checks to `ItemCategoryService`**

Full replacement of `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`:

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ItemCategoryService : IItemCategoryService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IWebHostEnvironment _env;
    private readonly ICurrentUserService _currentUser;

    private const string UploadFolder = "ItemCategories";

    public ItemCategoryService(
        IDbContextFactory<AppDbContext> dbFactory,
        IWebHostEnvironment env,
        ICurrentUserService currentUser)
    {
        _dbFactory = dbFactory;
        _env = env;
        _currentUser = currentUser;
    }

    public async Task<ServiceResult<PagedResult<ItemCategoryDto>>> GetPagedAsync(
        PagedItemCategoryRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.ItemCategories.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search));
            }

            query = request.SortLabel switch
            {
                "Name" => request.SortAscending
                    ? query.OrderBy(x => x.Name)
                    : query.OrderByDescending(x => x.Name),
                "CreatedAt" => request.SortAscending
                    ? query.OrderBy(x => x.CreatedAt)
                    : query.OrderByDescending(x => x.CreatedAt),
                _ => query.OrderBy(x => x.Name)
            };

            var totalCount = await query.CountAsync(ct);
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<PagedResult<ItemCategoryDto>>.Ok(new PagedResult<ItemCategoryDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult<PagedResult<ItemCategoryDto>>.Fail(ex.Message); }
    }

    public async Task<ServiceResult<ItemCategoryDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var cat = await db.ItemCategories.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (cat is null)
                return ServiceResult<ItemCategoryDto>.Fail("Category not found.");

            return ServiceResult<ItemCategoryDto>.Ok(MapToDto(cat));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult<ItemCategoryDto>.Fail(ex.Message); }
    }

    public async Task<ServiceResult> CreateAsync(CreateItemCategoryRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Add)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            db.ItemCategories.Add(new ItemCategory
            {
                Name = request.Name,
                Description = request.Description,
                ImageUrl = request.ImageUrl
            });
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult.Fail(ex.Message); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateItemCategoryRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var cat = await db.ItemCategories.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (cat is null)
                return ServiceResult.Fail("Category not found.");

            cat.Name = request.Name;
            cat.Description = request.Description;
            cat.ImageUrl = request.ImageUrl;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult.Fail(ex.Message); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var cat = await db.ItemCategories.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (cat is null)
                return ServiceResult.Fail("Category not found.");

            var imageUrl = cat.ImageUrl;
            db.ItemCategories.Remove(cat);
            await db.SaveChangesAsync(ct);

            TryDeleteImageFile(imageUrl);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult.Fail(ex.Message); }
    }

    public async Task<bool> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.ItemCategories.AsNoTracking()
            .Where(x => x.Name.ToLower() == name.ToLower());
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    public async Task<ServiceResult<string>> SaveImageAsync(
        Stream imageStream, string fileName, CancellationToken ct = default)
    {
        try
        {
            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", UploadFolder);
            Directory.CreateDirectory(uploadsDir);

            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext)) ext = ".jpg";

            var savedFile = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(uploadsDir, savedFile);

            await using var fs = File.Create(fullPath);
            await imageStream.CopyToAsync(fs, ct);

            return ServiceResult<string>.Ok($"/uploads/{UploadFolder}/{savedFile}");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult<string>.Fail(ex.Message); }
    }

    private void TryDeleteImageFile(string? imageUrl)
    {
        if (string.IsNullOrEmpty(imageUrl)) return;
        var prefix = $"/uploads/{UploadFolder}/";
        if (!imageUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            var fullPath = Path.Combine(_env.WebRootPath, imageUrl.TrimStart('/'));
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
        catch { /* best-effort cleanup */ }
    }

    private static ItemCategoryDto MapToDto(ItemCategory x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        Description = x.Description,
        ImageUrl = x.ImageUrl,
        CreatedAt = x.CreatedAt,
        CreatedBy = x.CreatedBy
    };
}
```

- [ ] **Step 3: Update `ItemCategoryServiceTests` constructor to pass `ICurrentUserService` to `ItemCategoryService`**

Find `_sut = new ItemCategoryService(new TestDbContextFactory(options, currentUser.Object), env.Object);` and replace with:

```csharp
_sut = new ItemCategoryService(new TestDbContextFactory(options, currentUser.Object), env.Object, currentUser.Object);
```

Also add two new tests that verify permission guards:

```csharp
[Fact]
public async Task CreateAsync_ReturnsFail_WhenNoAddPermission()
{
    // Arrange — override the default "allow all" setup
    var restrictedUser = new Mock<ICurrentUserService>();
    restrictedUser.Setup(s => s.UserId).Returns("restricted-user");
    restrictedUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(false);

    var options = new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
        .Options;
    var db = new AppDbContext(options, restrictedUser.Object);
    var env = new Mock<IWebHostEnvironment>();
    env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());
    var sut = new ItemCategoryService(new TestDbContextFactory(options, restrictedUser.Object), env.Object, restrictedUser.Object);

    var result = await sut.CreateAsync(new CreateItemCategoryRequest { Name = "X" });

    result.Success.Should().BeFalse();
    result.Message.Should().Contain("Access denied");
    db.Dispose();
}

[Fact]
public async Task DeleteAsync_ReturnsFail_WhenNoDeletePermission()
{
    var restrictedUser = new Mock<ICurrentUserService>();
    restrictedUser.Setup(s => s.UserId).Returns("restricted-user");
    restrictedUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(false);

    var options = new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
        .Options;
    var db = new AppDbContext(options, restrictedUser.Object);
    var env = new Mock<IWebHostEnvironment>();
    env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());
    var sut = new ItemCategoryService(new TestDbContextFactory(options, restrictedUser.Object), env.Object, restrictedUser.Object);

    var result = await sut.DeleteAsync(1);

    result.Success.Should().BeFalse();
    result.Message.Should().Contain("Access denied");
    db.Dispose();
}
```

- [ ] **Step 4: Run all tests**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All tests pass including the new permission guard tests.

- [ ] **Step 5: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): add service-layer permission guards to ItemCategoryService"
```

---

## Task 9: UI Updates — ItemCategoryList + NavMenu

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`

- [ ] **Step 1: Update `ItemCategoryList.razor` page attribute and action buttons**

Replace the top `@attribute` line in `ItemCategoryList.razor`:

Old:
```razor
@attribute [Authorize(Roles = "Admin,Manager")]
```

New:
```razor
@attribute [Authorize(Policy = "Permission:ItemCategories.View")]
```

Replace the "Add Category" button block with an `<AuthorizeView>` wrapper:

Old:
```razor
<MudItem xs="12" sm="6" md="8" Class="d-flex justify-end align-center">
    <MudButton Variant="Variant.Filled"
               Color="Color.Primary"
               StartIcon="@Icons.Material.Filled.Add"
               OnClick="OpenCreateDialog">
        @L["ItemCategories.NewCategory"]
    </MudButton>
</MudItem>
```

New:
```razor
<MudItem xs="12" sm="6" md="8" Class="d-flex justify-end align-center">
    <AuthorizeView Policy="Permission:ItemCategories.Add">
        <MudButton Variant="Variant.Filled"
                   Color="Color.Primary"
                   StartIcon="@Icons.Material.Filled.Add"
                   OnClick="OpenCreateDialog">
            @L["ItemCategories.NewCategory"]
        </MudButton>
    </AuthorizeView>
</MudItem>
```

Replace the action buttons cell in `<RowTemplate>`:

Old:
```razor
<MudTd>
    <MudIconButton Icon="@Icons.Material.Filled.Edit"
                   Size="Size.Small"
                   OnClick="@(() => OpenEditDialog(context))" />
    <MudIconButton Icon="@Icons.Material.Filled.Delete"
                   Size="Size.Small"
                   Color="Color.Error"
                   OnClick="@(() => DeleteCategory(context))" />
</MudTd>
```

New:
```razor
<MudTd>
    <AuthorizeView Policy="Permission:ItemCategories.Edit">
        <MudIconButton Icon="@Icons.Material.Filled.Edit"
                       Size="Size.Small"
                       OnClick="@(() => OpenEditDialog(context))" />
    </AuthorizeView>
    <AuthorizeView Policy="Permission:ItemCategories.Delete">
        <MudIconButton Icon="@Icons.Material.Filled.Delete"
                       Size="Size.Small"
                       Color="Color.Error"
                       OnClick="@(() => DeleteCategory(context))" />
    </AuthorizeView>
</MudTd>
```

- [ ] **Step 2: Add Permissions nav entry to `NavMenu.razor`**

In the `<AuthorizeView Roles="Admin">` section, inside the `<MudNavGroup Title="@L["Nav.Settings"]"...>`, add the Permissions link after the Users link:

Old:
```razor
<MudNavGroup Title="@L["Nav.Settings"]" Icon="@Icons.Material.Filled.Settings" Expanded="false">
    <MudNavLink Href="/users" Icon="@Icons.Material.Filled.People" Match="NavLinkMatch.Prefix">
        @L["Nav.Users"]
    </MudNavLink>
</MudNavGroup>
```

New:
```razor
<MudNavGroup Title="@L["Nav.Settings"]" Icon="@Icons.Material.Filled.Settings" Expanded="false">
    <MudNavLink Href="/users" Icon="@Icons.Material.Filled.People" Match="NavLinkMatch.Prefix">
        @L["Nav.Users"]
    </MudNavLink>
    <MudNavLink Href="/admin/permissions" Icon="@Icons.Material.Filled.AdminPanelSettings" Match="NavLinkMatch.Prefix">
        @L["Nav.Permissions"]
    </MudNavLink>
</MudNavGroup>
```

- [ ] **Step 3: Build**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): update ItemCategoryList to use permission policies and add Permissions nav entry"
```

---

## Task 10: Permissions Admin Page

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionList.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionList.razor.cs`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionRolePanel.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionRolePanel.razor.cs`

**Interfaces:**
- Consumes: `IRoleService.GetManageableRolesAsync()` → `ServiceResult<List<RoleDto>>`
- Consumes: `IPermissionService.GetRolePermissionsAsync(roleId)` → `ServiceResult<List<FeaturePermissionDto>>`
- Consumes: `IPermissionService.SaveRolePermissionsAsync(request)` → `ServiceResult`
- Consumes: `AppFeatures.Groups` for rendering grouped feature matrix

- [ ] **Step 1: Create `PermissionList.razor`**

File: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionList.razor`

```razor
@page "/admin/permissions"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Roles = "Admin")]
@using MSG.BlazorApp.Contracts.Roles

<AppPageTitle Title="@L["Permissions.Title"]" />

<div class="d-flex flex-column" style="height: calc(100dvh - 96px);">
    <MudText Typo="Typo.h4" Class="mb-4">@L["Permissions.Title"]</MudText>

    @if (_roles is null)
    {
        <MudProgressCircular Indeterminate="true" />
    }
    else if (_roles.Count == 0)
    {
        <MudAlert Severity="Severity.Info">No manageable roles found.</MudAlert>
    }
    else
    {
        <MudPaper Elevation="2" Class="pa-4 d-flex flex-column" Style="flex: 1; min-height: 0;">
            <MudTabs ActivePanelIndex="_activeIndex"
                     ActivePanelIndexChanged="OnTabChangedAsync"
                     Elevation="0"
                     Rounded="true"
                     ApplyEffectsToContainer="true"
                     PanelClass="pt-4">
                @foreach (var role in _roles)
                {
                    <MudTabPanel Text="@role.Name" ID="@role.Id">
                        <PermissionRolePanel RoleId="@role.Id"
                                             RoleName="@role.Name"
                                             IsDirtyChanged="OnPanelDirtyChanged" />
                    </MudTabPanel>
                }
            </MudTabs>
        </MudPaper>
    }
</div>
```

- [ ] **Step 2: Create `PermissionList.razor.cs`**

File: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionList.razor.cs`

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Roles;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Permissions;

public partial class PermissionList
{
    [Inject] private IRoleService RoleService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private List<RoleDto>? _roles;
    private int _activeIndex;
    private int _previousIndex;
    private bool _isDirty;

    protected override async Task OnInitializedAsync()
    {
        var result = await RoleService.GetManageableRolesAsync();
        _roles = result.Success ? result.Data : [];
    }

    private async Task OnTabChangedAsync(int newIndex)
    {
        if (_isDirty && newIndex != _previousIndex)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                L["Permissions.DirtyConfirmTitle"],
                L["Permissions.DirtyConfirmMessage"],
                yesText: L["Common.Discard"],
                cancelText: L["Common.Cancel"]);

            if (confirmed == true)
            {
                _isDirty = false;
                _activeIndex = newIndex;
                _previousIndex = newIndex;
            }
            else
            {
                _activeIndex = _previousIndex;
            }
        }
        else
        {
            _previousIndex = newIndex;
            _activeIndex = newIndex;
        }

        StateHasChanged();
    }

    private void OnPanelDirtyChanged(bool isDirty)
    {
        _isDirty = isDirty;
    }
}
```

- [ ] **Step 3: Create `PermissionRolePanel.razor`**

File: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionRolePanel.razor`

```razor
@using MSG.BlazorApp.Contracts.Permissions

@if (_loading)
{
    <MudProgressLinear Indeterminate="true" />
}
else
{
    @foreach (var (groupKey, features) in AppFeatures.Groups)
    {
        <MudText Typo="Typo.subtitle1" Class="mt-4 mb-2 mud-text-secondary">
            @L[$"Permissions.{groupKey}"]
        </MudText>

        <MudSimpleTable Dense="true" Bordered="true" Striped="true" Class="mb-4">
            <thead>
                <tr>
                    <th style="width: 40%;">@L["Permissions.Feature"]</th>
                    <th style="width: 15%; text-align: center;">@L["Permissions.CanView"]</th>
                    <th style="width: 15%; text-align: center;">@L["Permissions.CanAdd"]</th>
                    <th style="width: 15%; text-align: center;">@L["Permissions.CanEdit"]</th>
                    <th style="width: 15%; text-align: center;">@L["Permissions.CanDelete"]</th>
                </tr>
            </thead>
            <tbody>
                @foreach (var feature in features)
                {
                    var row = _rows.FirstOrDefault(r => r.Feature == feature);
                    if (row is null) continue;
                    <tr>
                        <td>@L[$"Permissions.Feature.{feature}"]</td>
                        <td style="text-align: center;">
                            <MudCheckBox T="bool" Value="row.CanView"
                                         ValueChanged="@(v => { row.CanView = v; NotifyDirty(); })" />
                        </td>
                        <td style="text-align: center;">
                            <MudCheckBox T="bool" Value="row.CanAdd"
                                         ValueChanged="@(v => { row.CanAdd = v; NotifyDirty(); })" />
                        </td>
                        <td style="text-align: center;">
                            <MudCheckBox T="bool" Value="row.CanEdit"
                                         ValueChanged="@(v => { row.CanEdit = v; NotifyDirty(); })" />
                        </td>
                        <td style="text-align: center;">
                            <MudCheckBox T="bool" Value="row.CanDelete"
                                         ValueChanged="@(v => { row.CanDelete = v; NotifyDirty(); })" />
                        </td>
                    </tr>
                }
            </tbody>
        </MudSimpleTable>
    }

    <div class="d-flex justify-end mt-2">
        <MudButton Variant="Variant.Filled"
                   Color="Color.Primary"
                   StartIcon="@Icons.Material.Filled.Save"
                   OnClick="SaveAsync"
                   Disabled="_saving">
            @if (_saving)
            {
                <MudProgressCircular Size="Size.Small" Indeterminate="true" Class="mr-2" />
            }
            @L["Common.Save"]
        </MudButton>
    </div>
}
```

- [ ] **Step 4: Create `PermissionRolePanel.razor.cs`**

File: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/PermissionRolePanel.razor.cs`

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Permissions;

public partial class PermissionRolePanel
{
    [Parameter] public string RoleId { get; set; } = string.Empty;
    [Parameter] public string RoleName { get; set; } = string.Empty;
    [Parameter] public EventCallback<bool> IsDirtyChanged { get; set; }

    [Inject] private IPermissionService PermissionService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private bool _loading = true;
    private bool _saving;
    private List<PermissionRow> _rows = [];

    private class PermissionRow
    {
        public string Feature { get; set; } = string.Empty;
        public bool CanView { get; set; }
        public bool CanAdd { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
    }

    protected override async Task OnParametersSetAsync()
    {
        if (string.IsNullOrEmpty(RoleId)) return;

        _loading = true;
        _rows = [];
        StateHasChanged();

        var result = await PermissionService.GetRolePermissionsAsync(RoleId);
        if (result.Success)
        {
            _rows = result.Data!.Select(dto => new PermissionRow
            {
                Feature   = dto.Feature,
                CanView   = dto.CanView,
                CanAdd    = dto.CanAdd,
                CanEdit   = dto.CanEdit,
                CanDelete = dto.CanDelete
            }).ToList();
        }

        _loading = false;
    }

    private void NotifyDirty() =>
        IsDirtyChanged.InvokeAsync(true);

    private async Task SaveAsync()
    {
        _saving = true;

        var request = new SaveRolePermissionsRequest(
            RoleId,
            _rows.Select(r => new FeaturePermissionDto(
                r.Feature, r.CanView, r.CanAdd, r.CanEdit, r.CanDelete)).ToList());

        var result = await PermissionService.SaveRolePermissionsAsync(request);

        if (result.Success)
        {
            Notification.ShowSuccess(L["Permissions.SaveSuccess"]);
            await IsDirtyChanged.InvokeAsync(false);
        }
        else
        {
            Notification.ShowError(result.Message ?? L["Permissions.SaveError"]);
        }

        _saving = false;
    }
}
```

- [ ] **Step 5: Build**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 6: Run all tests**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All tests pass.

- [ ] **Step 7: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Components/Pages/Admin/Permissions/
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(permissions): add PermissionList and PermissionRolePanel admin pages"
```

---

## Task 11: Final Build, Test, and Merge

- [ ] **Step 1: Full build**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: Build succeeded, 0 errors, 0 warnings (or only pre-existing warnings).

- [ ] **Step 2: Run full test suite**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All tests pass. No regressions.

- [ ] **Step 3: Manual smoke test checklist**

Start the app: `dotnet run --project src/MSG.BlazorApp.Web`

Verify:
1. Login as Admin → navigate to Settings → Permissions → page loads, shows tabs for Manager and User
2. Permissions matrix shows all 5 features grouped under Catalog and Admin
3. Toggle a checkbox for Manager → click Save → snackbar "Permissions saved successfully"
4. Login as Manager → verify Item Categories page is accessible (View=true seeded)
5. Verify Add button is visible for Manager (Add=true seeded)
6. Verify Delete button is hidden for Manager (Delete=false seeded)
7. Login as User → verify Item Categories page accessible (View=true seeded)
8. Verify Add/Edit/Delete buttons hidden for User role
9. Login as Admin → navigate to any page → all buttons visible (Admin short-circuit)

- [ ] **Step 4: Final commit and merge to master**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" checkout master
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" merge feature/permissions-management --no-ff -m "feat(permissions): add role permissions management system"
```
