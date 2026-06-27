# Role Permissions Management — Design Spec

**Date:** 2026-06-27  
**Status:** Approved  
**Scope:** Fine-grained, feature-level CRUD permissions per role with Admin UI, claim-based enforcement at both UI and service layers.

---

## Overview

Replace the current coarse-grained `[Authorize(Roles = "Admin,Manager")]` pattern with a **dynamic permission system** where each non-Admin role can be granted or revoked View/Add/Edit/Delete access to every feature in the application.

Permissions are defined in code (type-safe constants), stored in a dedicated DB table, baked into the user's `ClaimsPrincipal` at login, and enforced at both the Blazor UI layer and the service layer.

---

## Key Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Permission change propagation | Re-login required | Simpler; consistent with how ASP.NET Identity roles work |
| Enforcement scope | UI + service layer | Defense-in-depth; service returns `ServiceResult.Failure` on access denied |
| Feature definition | Code-defined static registry | Type-safe, zero orphan permissions, code is source of truth |
| Storage | Custom `FeaturePermissions` table | Cleaner schema than RoleClaims; 1 row per role/feature with 4 bool columns |
| Features scope | All admin pages + all catalog pages | Full control over every feature in the application |
| Permissions admin page access | Admin role only | Sensitive auth management stays Admin-only |
| Admin role | Always has all permissions | Short-circuited at claims factory — no DB rows needed |

---

## 1. Data Model

### `FeaturePermission` entity (Domain layer)

```
FeaturePermissions table
├── Id             int PK (auto-increment)
├── RoleId         string FK → Roles.Id  
├── Feature        string (e.g. "ItemCategories")
├── CanView        bool
├── CanAdd         bool
├── CanEdit        bool
├── CanDelete      bool
├── CreatedAt      DateTimeOffset  ┐
├── CreatedBy      string?         │ IAuditableEntity
├── UpdatedAt      DateTimeOffset? │
└── UpdatedBy      string?         ┘
```

- Unique constraint on `(RoleId, Feature)`
- Navigation property to `ApplicationRole`
- Implements `IAuditableEntity` — changes captured by existing audit log

### Seeding defaults

`SeedDataService` inserts default rows for every non-Admin role × every feature on startup (insert-only, never overwrites existing):

| Role | CanView | CanAdd | CanEdit | CanDelete |
|---|---|---|---|---|
| Manager | ✅ | ✅ | ✅ | ❌ |
| User | ✅ | ❌ | ❌ | ❌ |

---

## 2. Feature Registry (`AppFeatures`)

Static class in `MSG.BlazorApp.Contracts`, namespace `MSG.BlazorApp.Contracts.Permissions`.

```csharp
public static class AppFeatures
{
    // Catalog features
    public const string ItemCategories = "ItemCategories";

    // Admin features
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

    // Grouped for UI display and seeding enumeration
    public static readonly IReadOnlyDictionary<string, string[]> Groups = new Dictionary<string, string[]>
    {
        ["Catalog"] = [ItemCategories],
        ["Admin"]   = [Users, Roles, AuditLog, BackgroundJobs]
    };

    // All features flat — convenience for seeding and validation
    public static readonly IReadOnlyList<string> All =
        Groups.Values.SelectMany(v => v).ToList();

    // Builds a permission string: "ItemCategories.View"
    public static string Permission(string feature, string action) => $"{feature}.{action}";
}
```

**Permission claim format at runtime:**
- `ClaimType = "Permission"`
- `ClaimValue = "ItemCategories.View"` (one claim per enabled feature+action)

---

## 3. Authorization Enforcement

### 3a. Claims loading at login

`ApplicationUserClaimsPrincipalFactory.GenerateClaimsAsync` is extended:

1. If user is in Admin role → add all `Permission` claims for every feature × every action (no DB query).
2. Otherwise → load `FeaturePermissions` rows for all the user's roles, deduplicate by feature+action, add one `"Permission"` claim per enabled action.

### 3b. Dynamic policy provider

`PermissionPolicyProvider : IAuthorizationPolicyProvider` — placed in the Web layer, registered as singleton in DI replacing the default provider.

- Handles any policy name starting with `"Permission:"` — creates a policy on demand with a `PermissionRequirement`.
- Delegates all other policy names to the wrapped `DefaultAuthorizationPolicyProvider`.

```csharp
// Policy name format used in attributes:
[Authorize(Policy = "Permission:ItemCategories.View")]
```

### 3c. Requirement + Handler

```csharp
public record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.HasClaim("Permission", requirement.Permission))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
```

`PermissionAuthorizationHandler` registered as `Scoped` in DI.

### 3d. UI enforcement

Blazor page protection:
```csharp
@attribute [Authorize(Policy = "Permission:ItemCategories.View")]
```

Conditional button/action rendering:
```razor
<AuthorizeView Policy="Permission:ItemCategories.Add">
    <MudButton>Add</MudButton>
</AuthorizeView>

<AuthorizeView Policy="Permission:ItemCategories.Edit">
    <MudIconButton Icon="@Icons.Material.Filled.Edit" />
</AuthorizeView>

<AuthorizeView Policy="Permission:ItemCategories.Delete">
    <MudIconButton Icon="@Icons.Material.Filled.Delete" />
</AuthorizeView>
```

### 3e. Service layer enforcement

`ICurrentUserService` (scoped) wraps `IHttpContextAccessor` to expose permission checks to Infrastructure services:

```csharp
public interface ICurrentUserService
{
    string? UserId { get; }
    bool IsAdmin { get; }
    bool HasPermission(string permission);
}
```

Service method pattern (applied to all write operations on permissioned features):

```csharp
public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
{
    if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Delete)))
        return ServiceResult.Failure(L["Errors.AccessDenied"]);
    // ... proceed with deletion
}
```

`ICurrentUserService` is registered in `InfrastructureServiceExtensions`. Tests inject a mock implementation with controlled permissions.

---

## 4. Application & Infrastructure Layers

### Contracts (DTOs)

```csharp
public record FeaturePermissionDto(
    string Feature,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete
);

public record SaveRolePermissionsRequest(
    string RoleId,
    List<FeaturePermissionDto> Permissions
);

public record RoleDto(string Id, string Name, string? Description);
```

### `IPermissionService` (Application layer)

```csharp
public interface IPermissionService
{
    // Returns FeaturePermissionDto for every feature in AppFeatures.All.
    // Missing DB rows are returned as all-false defaults (never null).
    Task<ServiceResult<List<FeaturePermissionDto>>> GetRolePermissionsAsync(
        string roleId, CancellationToken ct = default);

    // Upserts all permissions for the role in one transaction.
    // Returns Failure if roleId is Admin or feature names are invalid.
    Task<ServiceResult> SaveRolePermissionsAsync(
        SaveRolePermissionsRequest request, CancellationToken ct = default);
}
```

### `PermissionService` (Infrastructure layer)

- Uses `IDbContextFactory<AppDbContext>` (existing pattern).
- `GetRolePermissionsAsync`: queries DB for the role's rows, merges with `AppFeatures.All` — all features always returned.
- `SaveRolePermissionsAsync`: validates caller is Admin via `ICurrentUserService`; validates all feature names against `AppFeatures.All`; wraps delete+insert in a transaction.

### `IRoleService` extension

```csharp
// Added to existing interface:
Task<ServiceResult<List<RoleDto>>> GetManageableRolesAsync(CancellationToken ct = default);
// Returns all roles whose NormalizedName != "ADMIN"
```

---

## 5. Blazor Admin UI

### Route & access

- Route: `/admin/permissions`
- `@attribute [Authorize(Roles = "Admin")]`
- Nav entry in Admin group: "Permissions" with `Icons.Material.Filled.AdminPanelSettings`

### Component structure

| Component | Responsibility |
|---|---|
| `PermissionList.razor` / `.razor.cs` | Page shell — loads non-Admin roles, renders `MudTabs` with one tab per role |
| `PermissionRolePanel.razor` / `.razor.cs` | Tab panel — owns load/save state for one role's permissions |

`PermissionRolePanel` is self-contained: each tab independently loads and saves without affecting other tabs.

### Layout

```
Permissions Management
─────────────────────────────────────
[Manager]  [User]  [... roles]

  CATALOG
  ┌──────────────────┬──────┬─────┬──────┬────────┐
  │ Feature          │ View │ Add │ Edit │ Delete │
  ├──────────────────┼──────┼─────┼──────┼────────┤
  │ Item Categories  │  ✓   │  ✓  │  ✓   │   □    │
  └──────────────────┴──────┴─────┴──────┴────────┘

  ADMIN
  ┌──────────────────┬──────┬─────┬──────┬────────┐
  │ Feature          │ View │ Add │ Edit │ Delete  │
  ├──────────────────┼──────┼─────┼──────┼────────┤
  │ Users            │  ✓   │  □  │  □   │   □    │
  │ Roles            │  ✓   │  □  │  □   │   □    │
  │ Audit Log        │  ✓   │  □  │  □   │   □    │
  │ Background Jobs  │  ✓   │  □  │  □   │   □    │
  └──────────────────┴──────┴─────┴──────┴────────┘

                               [Save Changes]
```

### Behavior

- Tab activate → skeleton loader → `GetRolePermissionsAsync` → renders matrix
- Checkboxes bound to local `List<FeaturePermissionDto>` — changes are local until saved
- Save → `SaveRolePermissionsAsync` → `MudSnackbar` success/failure — no page reload
- Dirty guard: switching tabs with unsaved changes shows `ShowMessageBoxAsync` confirmation
- All strings localized under `Permissions.*` resx keys

---

## 6. Files Added / Modified

### New files

| Path | Description |
|---|---|
| `Domain/Entities/FeaturePermission.cs` | Entity |
| `Contracts/Permissions/AppFeatures.cs` | Feature registry |
| `Contracts/DTOs/Permissions/FeaturePermissionDto.cs` | Read DTO |
| `Contracts/DTOs/Permissions/SaveRolePermissionsRequest.cs` | Write request |
| `Application/Interfaces/IPermissionService.cs` | Service interface |
| `Application/Interfaces/ICurrentUserService.cs` | Current user abstraction |
| `Infrastructure/Services/PermissionService.cs` | Service implementation |
| `Infrastructure/Services/CurrentUserService.cs` | Current user implementation |
| `Infrastructure/Migrations/<timestamp>_AddFeaturePermissions.cs` | EF migration |
| `Web/Authorization/PermissionRequirement.cs` | Auth requirement |
| `Web/Authorization/PermissionAuthorizationHandler.cs` | Auth handler |
| `Web/Authorization/PermissionPolicyProvider.cs` | Dynamic policy provider |
| `Web/Components/Pages/Admin/Permissions/PermissionList.razor` | Page |
| `Web/Components/Pages/Admin/Permissions/PermissionList.razor.cs` | Code-behind |
| `Web/Components/Pages/Admin/Permissions/PermissionRolePanel.razor` | Tab panel |
| `Web/Components/Pages/Admin/Permissions/PermissionRolePanel.razor.cs` | Code-behind |
| `Tests/.../PermissionAuthorizationHandlerTests.cs` | Handler unit tests |
| `Tests/.../PermissionServiceTests.cs` | Service unit tests |
| `Tests/.../CurrentUserServiceTests.cs` | Current user unit tests |

### Modified files

| Path | Change |
|---|---|
| `Domain/Entities/ApplicationRole.cs` | Add `FeaturePermissions` nav collection |
| `Infrastructure/Data/AppDbContext.cs` | Add `DbSet<FeaturePermission>`, configure entity |
| `Infrastructure/Persistence/SeedDataService.cs` | Seed default permissions |
| `Infrastructure/Services/ApplicationUserClaimsPrincipalFactory.cs` | Load permission claims |
| `Infrastructure/Services/RoleService.cs` | Add `GetManageableRolesAsync` |
| `Infrastructure/Extensions/InfrastructureServiceExtensions.cs` | Register `ICurrentUserService`, `IPermissionService` |
| `Infrastructure/Services/ItemCategoryService.cs` | Add `ICurrentUserService` checks on Add/Edit/Delete |
| `Web/Extensions/WebServiceExtensions.cs` | Register `PermissionPolicyProvider`, `PermissionAuthorizationHandler` |
| `Web/Components/Layout/NavMenu.razor` | Add Permissions nav entry |
| `Web/Components/Pages/Admin/ItemCategories/ItemCategoryList.razor` | Update `@attribute` + `<AuthorizeView>` wrappers |
| `Contracts/Localization/SharedResource.es.resx` | Add `Permissions.*` keys |
| `Contracts/Localization/SharedResource.en-US.resx` | Add `Permissions.*` keys |

---

## 7. Testing

### Unit tests

| Test | Covers |
|---|---|
| `PermissionAuthorizationHandlerTests` | Succeeds with matching claim; fails without; Admin claim covers all |
| `PermissionServiceTests` | Get fills defaults for missing rows; Save upserts correctly; rejects Admin role; rejects unknown features |
| `CurrentUserServiceTests` | `HasPermission` reads correct claim; `IsAdmin` reads role claim |

### Integration tests

Two additional test users seeded in `TestDbContextFactory`:
- `test-manager@test.com` — Manager role with known `FeaturePermission` set
- `test-user@test.com` — User role with restricted permissions

Integration tests call real `PermissionService` against test DB and assert `ServiceResult` success/failure based on seeded data. Service tests for `ItemCategoryService` inject a mock `ICurrentUserService`.

---

## 8. Localization Keys

All new keys added to both `SharedResource.es.resx` and `SharedResource.en-US.resx`:

```
Permissions.Title
Permissions.SaveSuccess
Permissions.SaveError
Permissions.Feature
Permissions.CanView
Permissions.CanAdd
Permissions.CanEdit
Permissions.CanDelete
Permissions.Catalog
Permissions.Admin
Permissions.DirtyConfirmTitle
Permissions.DirtyConfirmMessage
Errors.AccessDenied
```

---

## Out of Scope

- Roles CRUD page (create/edit/delete roles) — separate future feature
- User-level permission overrides (only role-level permissions)
- Permission expiry / time-boxed access
- API endpoint protection (no REST API in this app — Blazor Server only)
