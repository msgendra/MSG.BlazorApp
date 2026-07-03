# ItemCategories API Controller Design

## Purpose

Add a REST controller to `MSG.BlazorApp.Api` for managing `ItemCategory` resources, reusing the existing `IItemCategoryService` (no business-logic duplication), and enforcing the same fine-grained roles/policy-claims permission system (`Permission:<Feature>.<Action>`) already used by the Blazor Web app — not a simpler role-only check.

Building this surfaced two architectural gaps that this spec also fixes, because the feature cannot work correctly without them:

1. The permission-authorization classes live in `Web/Authorization/`, which `Api` cannot reference (Clean Architecture: `Api` and `Web` are sibling composition roots over `Infrastructure`, neither depends on the other).
2. JWTs issued by `/api/auth/login` don't carry `"Permission"` claims — only `sub`/`email`/`role` — so `[Authorize(Policy = "Permission:...")]` would silently fail for every API caller today.

## Architecture

```
Domain <- Contracts <- Application <- Infrastructure <- {Web, Api}
```

No new project references. `Infrastructure` becomes the shared home for the permission-authorization pieces (it already hosts `PermissionService`), so both `Web` and `Api` get them via `AddInfrastructureServices`. The new controller lives entirely in `Api` and calls the existing `IItemCategoryService` — it is a thin HTTP adapter, the same shape as the existing `AuthController`.

## Components

### Permission infrastructure relocation (no behavior change)

Move, unchanged, from `src/MSG.BlazorApp.Web/Authorization/` to `src/MSG.BlazorApp.Infrastructure/Authorization/`:
- `PermissionRequirement.cs`
- `PermissionPolicyProvider.cs`
- `PermissionAuthorizationHandler.cs`

`src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs` loses its two registrations:
```csharp
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
```
`src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` gains them. Both `Web` and `Api` get the custom policy provider/handler automatically from `AddInfrastructureServices` — no per-host duplication. (Registration order relative to each host's own `AddAuthorization()` call does not matter: ASP.NET Core's `AddAuthorization()` uses `TryAddSingleton` for the policy provider, so an already-registered custom provider always wins, and authorization handlers are additive by design.)

### Shared permission-claim computation

`IPermissionService` (Application) gains:
```csharp
Task<IReadOnlyList<string>> GetPermissionClaimValuesAsync(IList<string> roleNames, CancellationToken ct = default);
```
`PermissionService` (Infrastructure) implements it, extracting the logic currently inlined in `ApplicationUserClaimsPrincipalFactory.GenerateClaimsAsync`: if `roleNames` contains `"Admin"`, return every `AppFeatures.Permission(feature, action)` combination; otherwise look up `FeaturePermission` rows for those role names and return the granted `feature.action` strings.

`ApplicationUserClaimsPrincipalFactory` calls this new method instead of inlining the logic, and drops its now-unused `IDbContextFactory<AppDbContext>` dependency. Behavior for the cookie/Web login flow is identical — this is a refactor, not a behavior change.

### JWT gains permission claims

`IJwtTokenService.GenerateToken` gains a parameter:
```csharp
(string AccessToken, DateTime ExpiresAtUtc) GenerateToken(ApplicationUser user, IEnumerable<string> roles, IEnumerable<string> permissions);
```
`JwtTokenService` adds one `Claim("Permission", p)` per entry. `AuthController.Login` calls `IPermissionService.GetPermissionClaimValuesAsync(roles, ct)` after loading roles, and passes the result into `GenerateToken`. This is the only way `[Authorize(Policy = "Permission:...")]` can work for API callers — without it, every permission-gated endpoint would reject every JWT-authenticated user regardless of their actual permissions.

### Automatic FluentValidation for the API

MVC controllers do not run FluentValidation validators automatically — the Web app only invokes them manually via Blazored.FluentValidation inside Razor forms. Without extra wiring, `POST`/`PUT` on the new controller would silently skip `CreateItemCategoryRequestValidator`'s async name-uniqueness check entirely, an inconsistency with the Web UI's behavior. FluentValidation's own documentation states its historical ASP.NET Core pipeline integration is "no longer recommended" and does not support the async `MustAsync` rules this project already relies on. The currently-recommended path is the actively-maintained `SharpGrip.FluentValidation.AutoValidation` package (MVC action filter, full async support): add it to `Api` and call `AddFluentValidationAutoValidation()` in `AddApiServices`. This benefits every current and future Api controller, not just this one.

### New controller

`src/MSG.BlazorApp.Api/Controllers/ItemCategoriesController.cs`, route `api/item-categories`, calling the existing `IItemCategoryService` unchanged (except `CreateAsync`, see below):

| Endpoint | Policy | Success | Failure |
|---|---|---|---|
| `GET /api/item-categories` (`[FromQuery] PagedItemCategoryRequest`) | `Permission:ItemCategories.View` | 200, `PagedResult<ItemCategoryDto>` | 400 |
| `GET /api/item-categories/{id}` | `Permission:ItemCategories.View` | 200, `ItemCategoryDto` | 404 |
| `POST /api/item-categories` (`[FromBody] CreateItemCategoryRequest`) | `Permission:ItemCategories.Add` | 201 `CreatedAtAction`, `ItemCategoryDto` + `Location` header | 400 validation / 403 / 400 |
| `PUT /api/item-categories/{id}` (`[FromBody] UpdateItemCategoryRequest`) | `Permission:ItemCategories.Edit` | 204 | 400 (route/body id mismatch or validation) / 403 / 404 |
| `DELETE /api/item-categories/{id}` | `Permission:ItemCategories.Delete` | 204 | 403 / 404 / 409 (has related items) |

`IItemCategoryService.CreateAsync` changes return type from `ServiceResult` to `ServiceResult<ItemCategoryDto>` so the API can build a proper `201 Created` with `Location` header (REST best practice, confirmed via Context7). The one existing caller (`ItemCategoryCreateDialog.razor.cs`) uses `var result = await ItemCategoryService.CreateAsync(_model);` and only reads `.Success`/`.Message` — unaffected by the added `.Data`.

**Note on defense in depth:** `CreateAsync`/`UpdateAsync`/`DeleteAsync` already self-check permissions via `ICurrentUserService.HasPermission(...)` (unchanged) — the controller-level `[Authorize(Policy = ...)]` is the primary gate (matches the Web page's `@attribute [Authorize(Policy = "Permission:ItemCategories.View")]` pattern) and the service check is a secondary backstop. `GetPagedAsync`/`GetByIdAsync` have no service-level check, so the controller attribute is their *only* enforcement — this must not be omitted.

## Data Flow & Error Handling

**Login (updated):** `ValidateCredentialsAsync` (unchanged) → load roles → `GetPermissionClaimValuesAsync(roles, ct)` → `GenerateToken(user, roles, permissions)` now embeds `"Permission"` claims into the JWT alongside the existing claims.

**Reads:** JWT Bearer middleware validates the token → `[Authorize(Policy = "...View")]` checks the `"Permission"` claim → controller translates `ServiceResult`: `Success` → 200 with `Data`; `Fail` → 404. Missing/invalid token or missing permission claim → 401/403 before the action runs.

**Create:** `[Authorize(Policy = "...Add")]` → `SharpGrip.FluentValidation.AutoValidation` runs `CreateItemCategoryRequestValidator` (including the async uniqueness check) automatically → invalid → 400 `ValidationProblemDetails` → valid → `CreateAsync` (its internal `HasPermission` check is now redundant-but-harmless) → 201 with the new `ItemCategoryDto`.

**Update:** `[Authorize(Policy = "...Edit")]` → route/body id mismatch → 400 → validator runs automatically → invalid → 400 → `UpdateAsync` → `"Category not found."` → 404; other failure → 400; success → 204.

**Delete:** `[Authorize(Policy = "...Delete")]` → `DeleteAsync` → `"Category not found."` → 404; `"Cannot delete a category that has related items."` → 409; success → 204.

`ServiceResult` carries only a free-text message, not a structured error code, so the controller maps failures by matching the known literal strings from `ItemCategoryService` (`"Access denied."` → 403, `"Category not found."` → 404, `"Cannot delete a category that has related items."` → 409, anything else → 400). This is a pragmatic, scoped choice for this one controller — a structured error-code enum on `ServiceResult` would be a cleaner long-term fix across all services, but that's a larger cross-cutting change out of scope here.

## Testing

- `PermissionServiceTests` — `GetPermissionClaimValuesAsync`: Admin role returns every `feature.action` combination; a role with specific `FeaturePermission` rows returns exactly the granted ones; a role with none returns an empty list.
- `ApplicationUserClaimsPrincipalFactoryTests` — confirms `"Permission"` claims are still added correctly now that the factory delegates to `IPermissionService` (add minimal coverage if none exists yet).
- `JwtTokenServiceTests` — extend for the new `permissions` parameter: the generated token contains the expected `"Permission"` claims.
- `AuthControllerTests` — extend the success-path test to verify `IPermissionService.GetPermissionClaimValuesAsync` is called and its result flows into `GenerateToken`.
- `ItemCategoriesControllerTests` — one test per action/branch: success paths (200/201/204) and each failure mapping (400/403/404/409), using mocked `IItemCategoryService` — no live database, per this project's testing rule.

## Follow-up Work (Not in This Pass)

- Image upload endpoint (`SaveImageAsync` equivalent) for `ItemCategories` — deferred; `ImageUrl` is a plain string field on create/update for now.
- A structured error-code enum on `ServiceResult` (replacing message-string matching for HTTP status mapping) — would benefit every service-backed controller, not just this one.
- Applying the same `IItemCategoryService`-style controller pattern to other resources (Items, Currencies, Users, etc.) now that the permission-claims JWT plumbing and auto-validation wiring exist for the whole `Api` project.
