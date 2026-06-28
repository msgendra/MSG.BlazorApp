# .NET Architecture Rules

## Project
- Solution file: `MSG.BlazorApp.slnx`
- Default admin: `admin@msgapp.com` / `Admin@123456` (override via `Seed` section in appsettings.json)
- Roles: `Admin`, `Manager`, `User` — seeded on startup by `SeedDataService`

## Solution Structure
Clean Architecture — strict dependency flow:
```
Domain <- Contracts <- Application <- Infrastructure <- Web
Tests   -> Domain, Contracts, Application, Infrastructure
```
Never reference a outer layer from an inner one. Domain has zero infrastructure dependencies.

## Project Roles
| Project | Responsibility |
|---|---|
| `Domain` | Entities, interfaces (IAuditableEntity). No EF Core, no HTTP. |
| `Contracts` | DTOs, `ServiceResult<T>`, `PagedResult<T>`. No domain entities exposed. |
| `Application` | Service interfaces (`IAuthService`, `IUserService`, etc.), FluentValidation validators. No implementations. |
| `Infrastructure` | EF Core `AppDbContext`, Identity, service implementations, `SeedDataService`. |
| `Web` | Blazor pages, layouts, `Program.cs`. Composes everything. |
| `Tests` | Unit tests only. No integration tests against a live database. |

## Dependency Injection Pattern
Each layer registers itself via a single extension method:
```csharp
// Web (Serilog, MudBlazor, NotificationService, RazorComponents)
builder.AddWebServices();          // WebApplicationBuilder overload

// Application
services.AddApplicationServices();

// Infrastructure
services.AddInfrastructureServices(configuration);
```
`Program.cs` calls all three — nothing else. Never register cross-layer services inside a library.

Web-layer registrations live in `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`.
Endpoint mappings (`/auth/perform-login`, `MapRazorComponents`) live in `src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs` — call `app.MapWebEndpoints()` in `Program.cs`.

## Service Lifetime
- **Scoped** for all application services (`IAuthService`, `IUserService`, `IRoleService`, `ICurrentUserService`, `IEmailSender`).
- **Scoped** for `AppDbContext` — registered via `AddDbContextFactory<AppDbContext>(options, ServiceLifetime.Scoped)`, **not** `AddDbContext`. See below.
- **Singleton** only for stateless utilities (e.g., `ILookupNormalizer`).

## IDbContextFactory for Blazor Server

Register `AppDbContext` with the factory pattern and `ServiceLifetime.Scoped`:

```csharp
services.AddDbContextFactory<AppDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
    {
        npgsql.EnableRetryOnFailure();
    }), ServiceLifetime.Scoped);
```

**Why factory:** Blazor Server circuits share a single scope. Concurrent UI interactions (e.g. rapid filter changes in `MudTable`) trigger concurrent EF queries on the same `DbContext` instance — EF throws `InvalidOperationException: A second operation was started on this context instance`. The factory pattern creates a fresh context per service method call.

**Why Scoped (not the default Singleton):** `AppDbContext` constructor takes `ICurrentUserService` (scoped). A singleton factory cannot resolve scoped dependencies from the root provider — app crashes at startup with `Cannot resolve scoped service 'ICurrentUserService' from root provider`. Scoped lifetime ties the factory to the Blazor circuit; each `CreateDbContextAsync()` still creates a fresh, independent context.

**Service pattern** — each method creates and disposes its own context:
```csharp
public async Task<ServiceResult<...>> GetSomethingAsync(CancellationToken ct = default)
{
    await using var db = await _dbFactory.CreateDbContextAsync(ct);
    try
    {
        // ... query ...
        return ServiceResult<...>.Ok(result);
    }
    catch (OperationCanceledException)
    {
        throw;  // never treat cancellation as a failure
    }
    catch (Exception ex)
    {
        return ServiceResult<...>.Fail(ex.Message);
    }
}
```

## AsNoTracking for List Reads (Blazor Server Concurrency)

**Rule:** All service methods that load a list for display (not for mutation) **must** use `AsNoTracking()`.

```csharp
// Correct — list page
var users = await _userManager.Users.AsNoTracking().ToListAsync();

// Wrong — leaves tracked entities in the circuit-scoped DbContext
var users = await _userManager.Users.ToListAsync();
```

**Why:** Blazor Server circuits share a single scoped `DbContext` for the lifetime of the circuit. When a list loads user entities and tracks them, Identity operations (login, password change) in a separate HTTP request will update `ConcurrencyStamp` in the DB. The circuit's tracked entity still holds the old stamp. When the admin subsequently tries to delete/update that user, EF's optimistic concurrency check (WHERE clause on `ConcurrencyStamp`) matches zero rows → `DbUpdateConcurrencyException: Optimistic concurrency failure, object has been modified`.

**Also relevant for `UserManager` list reads:** `_userManager.Users` is a `DbSet<ApplicationUser>` — it honours `.AsNoTracking()` exactly like any EF query.

**Single-entity reads for mutation** (edit dialogs, toggle, delete): these should still use `FindByIdAsync` / `FindByEmailAsync` so they always go to the DB and get a fresh `ConcurrencyStamp`.

## OperationCanceledException in MudTable ServerData

`MudTable` automatically cancels the previous `ServerData` task when a new reload is triggered (rapid filter changes). The token propagates through to EF queries.

**Rule:** Services must rethrow `OperationCanceledException` — never swallow it into `ServiceResult.Fail`.

**Rule:** The component's `ServerReload` method catches it silently and returns empty data — no error notification:
```csharp
private async Task<TableData<T>> ServerReload(TableState state, CancellationToken ct)
{
    try { return await LoadDataAsync(state, ct); }
    catch (OperationCanceledException) { return new TableData<T> { Items = [], TotalItems = 0 }; }
}
```
Extract the actual query into a private `LoadDataAsync` so the try/catch wrapper stays clean.

## TestDbContextFactory Pattern (Unit Tests)

**Do NOT** use `Mock<IDbContextFactory<AppDbContext>>`. In EF Core 10, `CreateDbContextAsync` is a full interface method — Moq returns `null` for unconfigured methods. The service calls `CreateDbContextAsync`, gets null, NPEs, and returns `Fail`, causing every test to fail.

**Use a concrete inner class:**
```csharp
private sealed class TestDbContextFactory(
    DbContextOptions<AppDbContext> options,
    ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext() => new(options, currentUser);
    public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(CreateDbContext());
}
```

## ServiceResult Pattern
All service methods return `ServiceResult` or `ServiceResult<T>`. Never throw exceptions to the UI layer.
```csharp
// Success
return ServiceResult<T>.Ok(data);
return ServiceResult.Ok("Message");

// Failure
return ServiceResult.Fail("Error message.", errors);
return ServiceResult<T>.Fail("Not found.");
```
Callers check `result.Success` before using `result.Data`.

## ASP.NET Core Identity Setup
```csharp
services.AddIdentity<ApplicationUser, ApplicationRole>(options => { ... })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();
```
- Always `AddIdentity` — **never** `AddDefaultIdentity` (does not support `ApplicationRole`).
- `AddCascadingAuthenticationState()` in `Program.cs` — **not** a `<CascadingAuthenticationState>` wrapper in a component.
- `app.UseAuthentication()` and `app.UseAuthorization()` **are required** in `Program.cs` — without them the Identity cookie is never read and users are always anonymous, causing circuit exceptions. Place them after `UseStaticFiles()` and before `UseAntiforgery()`.

## Domain: Accessing ASP.NET Core Types
The `Domain` project uses a `FrameworkReference` (not a NuGet package) to access `IdentityUser`/`IdentityRole`:
```xml
<ItemGroup>
  <FrameworkReference Include="Microsoft.AspNetCore.App" />
</ItemGroup>
```
Do **not** add `Microsoft.AspNetCore.Identity.EntityFrameworkCore` to `Domain` — that couples domain to EF Core.

## Entity Base Patterns
- Regular entities extend `AuditableEntity` (abstract class implementing `IAuditableEntity`).
- `ApplicationUser` extends `IdentityUser` and implements `IAuditableEntity` directly (cannot extend two base classes).
- Audit fields (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`) are populated automatically in `AppDbContext.SaveChangesAsync`.

## EF Core Conventions
- Table names strip the `AspNet` prefix: `Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`.
- Configure via `ToTable()` in `OnModelCreating`, not data annotations.
- Migrations command: `dotnet ef migrations add <Name> --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`

## Code-Behind Pattern
Every Razor component with logic must have a `.razor.cs` partial class. No `@code` blocks in `.razor` files.

```
Login.razor          ← directives + markup only (no @inject, no @code)
Login.razor.cs       ← partial class with [Inject] properties, fields, lifecycle, handlers
```

Rules:
- Class name matches the component name; namespace matches the folder path under the root namespace `MSG.BlazorApp.Web`.
- Use `[Inject]` attributes (private properties) — **never** `@inject` directives in the `.razor` file.
- `[Parameter]` must be `public`. `[CascadingParameter]` and `[SupplyParameterFromQuery]` may be `private`.
- `_Imports.razor` `@using` statements do **not** apply to `.razor.cs` — add explicit C# `using` statements.
- Key namespaces not in implicit usings that must be added: `Microsoft.AspNetCore.Components` (for `[Inject]`, `[Parameter]`, `NavigationManager`, `[SupplyParameterFromQuery]`), `Microsoft.JSInterop` (for `IJSRuntime`), `MudBlazor` (for dialog/snackbar types).

```csharp
namespace MSG.BlazorApp.Web.Components.Pages.Auth;

public partial class Login
{
    [Inject] private IAuthService AuthService { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [SupplyParameterFromQuery] private string? ReturnUrl { get; set; }

    private bool _loading;

    private async Task HandleLogin() { ... }
}
```

## Configuration Access
Inject `IConfiguration` into services only at the Infrastructure or Web layer. Domain and Application must not reference `IConfiguration`.
```csharp
public class MyService(IConfiguration config)
{
    var value = config["Section:Key"];
}
```

## Feature Flags
Feature toggles live under the `Features` section in `appsettings.json`:
```json
"Features": {
  "EnableRegistration": true
}
```
Read in a code-behind via the already-injected `IConfiguration`:
```csharp
_registerEnabled = Configuration.GetValue<bool>("Features:EnableRegistration");
```
Use `OnInitialized` / `OnInitializedAsync` to act on flags (e.g., redirect away from a disabled page).

## EF Core — Global Query Filter Matching

When a non-soft-deletable entity has a **required** relationship to a soft-deletable entity, EF warns:
> "Entity 'X' has a global query filter defined and is the required end of a relationship with entity 'Y'."

Fix: add a matching `HasQueryFilter` on the dependent entity that references the parent's `IsDeleted`:
```csharp
builder.Entity<ItemMultimedia>(e =>
{
    // ...
    e.HasQueryFilter(m => !m.Item.IsDeleted);
});
```
This ensures queries on `ItemMultimedia` never return rows whose parent `Item` is soft-deleted. Apply this to any `AuditableEntity` with a non-nullable FK to a `SoftDeletableEntity`.

No migration needed — this is a runtime filter only.

## Unit Test — Post-Delete Verification Pattern

After a service `DeleteAsync` (which uses a factory-created context internally), verifying via the test's own `_db` instance using `FindAsync` returns stale tracked entities — `FindAsync` checks the change tracker first.

**Always use `AsNoTracking().FirstOrDefaultAsync()` for post-delete checks in tests:**
```csharp
// Wrong — hits change tracker, returns stale entity
var deleted = await _db.Items.FindAsync(id);

// Correct — bypasses tracker, reads from actual DB
var deleted = await _db.Items.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
deleted.Should().BeNull();
```

## FluentValidation — Async Rules (MustAsync)

**When a validator has `MustAsync` rules, all tests must use `TestValidateAsync`.** Calling sync `TestValidate` throws `AsyncValidatorInvokedSynchronouslyException`.

**`.When()` applies to the entire preceding chain in the same `RuleFor` call.** Adding `.When(x => !string.IsNullOrWhiteSpace(x.Name))` after `.NotEmpty().MaximumLength(200).MustAsync(...)` suppresses `NotEmpty` for empty input — the whole chain is guarded. Fix: split into two separate `RuleFor` chains:

```csharp
// Sync rules — no When guard needed
RuleFor(x => x.Name)
    .NotEmpty()
    .MaximumLength(200);

// Async uniqueness — own chain so When only guards MustAsync
RuleFor(x => x.Name)
    .MustAsync(async (name, ct) => !await service.NameExistsAsync(name, ct: ct))
    .WithMessage(_ => localizer["Validation.Key"])
    .When(x => !string.IsNullOrWhiteSpace(x.Name));
```

For Update validators that need to exclude the current record, use the three-arg overload:
```csharp
.MustAsync(async (request, name, ct) => !await service.NameExistsAsync(name, request.Id, ct))
```

Validators with async rules are resolved from DI — services can be constructor-injected. `AddValidatorsFromAssemblyContaining` registers them automatically.

## Logging
Serilog two-stage bootstrap — always:
```csharp
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();
// ...
builder.Host.UseSerilog((context, services, config) =>
    config.ReadFrom.Configuration(context.Configuration)
          .ReadFrom.Services(services)
          .Enrich.FromLogContext());
```
Never configure Serilog only from code — always defer to `appsettings.json` via `ReadFrom.Configuration`.
