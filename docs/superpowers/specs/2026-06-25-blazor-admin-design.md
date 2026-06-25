# MSG.BlazorApp — Architecture Design Spec

**Date:** 2026-06-25  
**Author:** Mariano S. Gendra  
**Status:** Approved  
**Stack:** .NET 10 · Blazor Web App · MudBlazor · PostgreSQL · EF Core · ASP.NET Core Identity · Serilog · FluentValidation  

---

## 1. Overview

A multilayer monolithic .NET 10 admin application built with MudBlazor. The first version delivers a complete authentication shell (Login, Register, Forgot Password, Reset Password) and a user management module (list, create, edit, assign roles). All architectural decisions are validated against Context7 (official Microsoft and library docs).

### Goals

- Clean, maintainable codebase manageable by a single developer
- Full unit test coverage on the Application layer from day one
- Identity-based auth with role management (Admin, Manager, User)
- Structured logging via Serilog to a rolling file sink
- Database-first with EF Core migrations on PostgreSQL

---

## 2. Solution Structure

```
MSG.BlazorApp.slnx
├── src/
│   ├── MSG.BlazorApp.Domain
│   ├── MSG.BlazorApp.Contracts
│   ├── MSG.BlazorApp.Application
│   ├── MSG.BlazorApp.Infrastructure
│   └── MSG.BlazorApp.Web
└── tests/
    └── MSG.BlazorApp.Tests
```

### Dependency Rules (inner layers never reference outer)

```
Web → Application → Domain
Web → Infrastructure          (DI wiring only — Program.cs)
Infrastructure → Application  (implements interfaces)
Infrastructure → Domain
Contracts → (none)            (referenced by Application + Web)
Tests → Application           (tests services via mocked interfaces)
```

---

## 3. Domain Layer (`MSG.BlazorApp.Domain`)

**No external NuGet dependencies — pure C#.**

### `IAuditableEntity`

Shared audit interface implemented by all auditable types:

```
CreatedAt  : DateTime
UpdatedAt  : DateTime?
CreatedBy  : string?
UpdatedBy  : string?
```

### `AuditableEntity : IAuditableEntity`

Base class for future non-Identity domain entities.

### `ApplicationUser : IdentityUser, IAuditableEntity`

Extends Identity with app-specific fields. Personal data fields are decorated with `[PersonalData]` for GDPR compliance.

| Property | Type | Notes |
|----------|------|-------|
| FirstName | string | Required |
| LastName | string | Required |
| IsActive | bool | Soft-disable without deleting |
| CreatedAt | DateTime | Auto-set by DbContext |
| UpdatedAt | DateTime? | Auto-set by DbContext |
| CreatedBy | string? | Auto-set by DbContext |
| UpdatedBy | string? | Auto-set by DbContext |
| BirthDate | DateOnly? | `[PersonalData]` |
| Address | string? | `[PersonalData]` |
| ZipCode | string? | `[PersonalData]` |
| Country | string? | `[PersonalData]` |
| Avatar | string? | File path or URL; null → show default MudAvatar icon |

### `ApplicationRole : IdentityRole`

| Property | Type | Notes |
|----------|------|-------|
| Description | string? | Optional role description |

---

## 4. Contracts Layer (`MSG.BlazorApp.Contracts`)

**No external NuGet dependencies — pure C#. No project dependencies.**

Shared boundary layer for DTOs and request/response models. Safe to reference from any layer or future API client.

### Auth Contracts (`Contracts/Auth/`)

| Type | Fields |
|------|--------|
| `LoginRequest` | Email, Password, RememberMe |
| `RegisterRequest` | FirstName, LastName, Email, Password, ConfirmPassword |
| `ForgotPasswordRequest` | Email |
| `ResetPasswordRequest` | Email, Token, NewPassword, ConfirmPassword |

### User Management Contracts (`Contracts/Users/`)

| Type | Fields |
|------|--------|
| `UserDto` | Id, Email, FirstName, LastName, IsActive, CreatedAt, Avatar, Roles[] |
| `CreateUserRequest` | FirstName, LastName, Email, Password, Roles[] |
| `UpdateUserRequest` | FirstName, LastName, IsActive, BirthDate, Address, ZipCode, Country, Avatar, Roles[] |
| `AssignRolesRequest` | UserId, Roles[] |
| `RoleDto` | Id, Name, Description |

### Common (`Contracts/Common/`)

| Type | Purpose |
|------|---------|
| `PagedRequest` | Page, PageSize, SearchTerm |
| `PagedResult<T>` | Items, TotalCount, Page, PageSize |
| `ServiceResult` | Success, Message, Errors[] — uniform service return |
| `ServiceResult<T>` | Extends ServiceResult with typed Data property |

`ServiceResult` is the core pattern — every Application service returns it instead of throwing exceptions. Error handling in Blazor components stays clean and predictable.

---

## 5. Application Layer (`MSG.BlazorApp.Application`)

**Key packages:** `FluentValidation`, `FluentValidation.DependencyInjectionExtensions`

Organized into feature folders: `Auth/`, `Users/`, `Roles/`, `Common/`.

### Service Interfaces

| Interface | Responsibility |
|-----------|---------------|
| `IAuthService` | Login, logout, register, forgot password, reset password |
| `IUserService` | CRUD users, assign roles, paginated listing, toggle active |
| `IRoleService` | List roles, get by id |
| `IEmailSender` | Send email (stub implementation lives in Infrastructure) |
| `ICurrentUserService` | Exposes `UserId : string?` of the authenticated user — consumed by `AppDbContext` to auto-populate `CreatedBy` / `UpdatedBy` audit fields |

**Note on repositories:** `UserManager<ApplicationUser>` and `RoleManager<ApplicationRole>` are well-abstracted and mockable via Moq. Services receive them via DI directly — no additional repository wrapper needed.

### Service Implementations

All services return `ServiceResult` or `ServiceResult<T>`. Exceptions are caught and returned as failed results — they are never allowed to bubble to the UI layer.

### FluentValidation Validators

Auto-registered via `AddValidatorsFromAssemblyContaining<T>()` — no manual per-validator registration.

| Validator | Key rules |
|-----------|----------|
| `LoginRequestValidator` | Email format, password required |
| `RegisterRequestValidator` | Password strength (8+ chars, upper, lower, digit, special), ConfirmPassword match |
| `ForgotPasswordRequestValidator` | Email format |
| `ResetPasswordRequestValidator` | Token required, NewPassword strength, match |
| `CreateUserRequestValidator` | Name required, email format, password strength, at least one role |
| `UpdateUserRequestValidator` | Name required |

### DI Registration

Single extension method `AddApplicationServices(IServiceCollection services)` consumed by `Program.cs`:

```csharp
services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();
services.AddScoped<IAuthService, AuthService>();
services.AddScoped<IUserService, UserService>();
services.AddScoped<IRoleService, RoleService>();
```

---

## 6. Infrastructure Layer (`MSG.BlazorApp.Infrastructure`)

**Key packages:** `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Npgsql.EntityFrameworkCore.PostgreSQL`, `Serilog.AspNetCore`, `Serilog.Sinks.File`

### `AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>`

#### Table Renaming (strip `AspNet` prefix)

Configured in `OnModelCreating` via `ToTable()`:

| Default EF Name | Renamed To |
|----------------|------------|
| AspNetUsers | Users |
| AspNetRoles | Roles |
| AspNetUserRoles | UserRoles |
| AspNetUserClaims | UserClaims |
| AspNetUserLogins | UserLogins |
| AspNetUserTokens | UserTokens |
| AspNetRoleClaims | RoleClaims |

#### Audit Auto-Population

`SaveChangesAsync` override auto-sets audit fields via `ChangeTracker` — services never set these manually:

```csharp
public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
{
    var entries = ChangeTracker.Entries<IAuditableEntity>()
        .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified);

    foreach (var entry in entries)
    {
        entry.Entity.UpdatedAt = DateTime.UtcNow;
        entry.Entity.UpdatedBy = _currentUserService.UserId;

        if (entry.State == EntityState.Added)
        {
            entry.Entity.CreatedAt = DateTime.UtcNow;
            entry.Entity.CreatedBy = _currentUserService.UserId;
        }
    }

    return await base.SaveChangesAsync(cancellationToken);
}
```

### `SeedDataService`

Runs on startup inside an `IServiceScope` (after `app.Build()`, before `app.Run()`). Fully idempotent.

1. Creates roles: `Admin`, `Manager`, `User` — skips if already exists
2. Creates default Admin user from `appsettings.json` (`Seed:AdminEmail`, `Seed:AdminPassword`) — skips if already exists
3. Assigns Admin user to the `Admin` role

### `EmailSenderStub : IEmailSender`

Logs to `ILogger<EmailSenderStub>` with a `// TODO: replace with real provider` comment. Implements the `IEmailSender` interface defined in Application.

### Serilog — Two-Stage Bootstrap (Context7 confirmed)

Bootstrap logger initialized before host builds (catches startup errors). Full config loaded from `appsettings.json`:

```csharp
// Program.cs — before WebApplication.CreateBuilder
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Services.AddSerilog((services, lc) => lc
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services));
    // ...
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
```

### Identity Registration

Must use `AddIdentity` (not `AddDefaultIdentity`) to support custom `ApplicationRole`:

```csharp
services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireDigit = true;
    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();
```

### Npgsql Registration (Context7 confirmed)

```csharp
services.AddNpgsql<AppDbContext>(connectionString,
    o => o.SetPostgresVersion(16, 0).EnableRetryOnFailure());
```

### DI Registration

Single extension method `AddInfrastructureServices(IServiceCollection services, IConfiguration config)`:

```csharp
services.AddNpgsql<AppDbContext>(...);
services.AddIdentity<ApplicationUser, ApplicationRole>(...);
services.AddScoped<IEmailSender, EmailSenderStub>();
services.AddScoped<ICurrentUserService, CurrentUserService>();
services.AddScoped<SeedDataService>();
// In Program.cs (Web layer):
builder.Services.AddCascadingAuthenticationState();
```

---

## 7. Web Layer (`MSG.BlazorApp.Web`)

**Key packages:** `MudBlazor`, `Blazored.FluentValidation`

**Render mode strategy:** No global render mode set on `<Routes>`. Each page declares its own:
- Auth pages → SSR (no `@rendermode` attribute — default static)
- Admin pages → `@rendermode InteractiveServer` per page

**Auth state (.NET 10):** `builder.Services.AddCascadingAuthenticationState()` registered in `Program.cs` — no `<CascadingAuthenticationState>` wrapper needed in components (deprecated in .NET 8+).

### Project Structure

```
MSG.BlazorApp.Web/
├── Components/
│   ├── App.razor
│   ├── Routes.razor
│   ├── Layout/
│   │   ├── AuthLayout.razor          ← Centered card, no sidebar
│   │   ├── AdminLayout.razor         ← AppBar + Responsive Drawer + MainContent
│   │   └── NavMenu.razor             ← MudNavMenu with MudNavLink items
│   ├── Pages/
│   │   ├── Auth/
│   │   │   ├── LoginPage.razor
│   │   │   ├── RegisterPage.razor
│   │   │   ├── ForgotPasswordPage.razor
│   │   │   └── ResetPasswordPage.razor
│   │   └── Admin/
│   │       ├── DashboardPage.razor
│   │       └── Users/
│   │           ├── UsersPage.razor
│   │           ├── CreateUserPage.razor
│   │           └── EditUserPage.razor
│   └── Shared/
│       ├── UserAvatar.razor           ← MudAvatar with MudImage FallbackSrc
│       ├── PageHeader.razor           ← Consistent h5 + breadcrumb
│       └── ConfirmDialog.razor        ← Reusable MudDialog confirm prompt
└── wwwroot/
    ├── app.css
    └── avatars/                       ← Avatar file storage (v1, local)
```

### Routing & Authorization

`Routes.razor` — `AuthorizeRouteView` without `CascadingAuthenticationState` wrapper (.NET 8+ confirmed):

```razor
<AuthorizeRouteView RouteData="routeData" DefaultLayout="typeof(AdminLayout)">
    <NotAuthorized>
        <RedirectToLogin />
    </NotAuthorized>
    <Authorizing>
        <MudProgressCircular Indeterminate="true" />
    </Authorizing>
</AuthorizeRouteView>
```

| Page | Layout | Render Mode | Attribute |
|------|--------|-------------|-----------|
| Login, Register, ForgotPwd, ResetPwd | AuthLayout | SSR | None |
| Dashboard | AdminLayout | InteractiveServer | `[Authorize]` |
| Users, Create, Edit | AdminLayout | InteractiveServer | `[Authorize(Roles = "Admin")]` |

### SSR Auth Pages Pattern (.NET 10 confirmed)

```razor
<EditForm Enhance FormName="login" Model="Model" OnValidSubmit="HandleLogin">
    <DataAnnotationsValidator />
    ...
</EditForm>

@code {
    [SupplyParameterFromForm]
    private LoginRequest? Model { get; set; }

    protected override void OnInitialized() => Model ??= new();
}
```

`Enhance` enables enhanced navigation (no full page reload). `Model ??= new()` prevents overwriting posted form data.

### Admin Layout (MudBlazor — Context7 confirmed)

```razor
<MudLayout>
    <MudAppBar Elevation="1">
        <MudIconButton Icon="@Icons.Material.Filled.Menu"
                       OnClick="DrawerToggle" Color="Color.Inherit" />
        <MudSpacer />
        <UserAvatar />
    </MudAppBar>
    <MudDrawer @bind-Open="_drawerOpen" Variant="DrawerVariant.Responsive" Elevation="2">
        <MudDrawerHeader>
            <MudText Typo="Typo.h6">MSG Admin</MudText>
        </MudDrawerHeader>
        <NavMenu />
    </MudDrawer>
    <MudMainContent>@Body</MudMainContent>
</MudLayout>
```

### Dashboard

Three `MudCard` stats widgets:

| Card | Data source |
|------|------------|
| Total Users | `UserManager.Users.Count()` |
| Active Users | Users where `IsActive = true` |
| Total Roles | `RoleManager.Roles.Count()` |

### User Management

- **`UsersPage`** — `MudTable` with quick-filter (`Func<UserDto, bool>`), `MudTablePager`, action buttons (Edit, Toggle Active)
- **`CreateUserPage` / `EditUserPage`** — shared `UserForm` component with `FluentValidationValidator` (from `Blazored.FluentValidation`), `MudSelect` (multi) for role assignment, avatar upload
- **`UserAvatar`** — `MudAvatar` + `MudImage` with `FallbackSrc` for null avatar fallback

### Validation Strategy

| Context | Approach |
|---------|---------|
| Service layer | `IValidator<T>.ValidateAsync()` — primary, always runs |
| SSR auth forms | `DataAnnotationsValidator` — client-side UX hints |
| Interactive admin forms | `Blazored.FluentValidation` → `<FluentValidationValidator />` |

---

## 8. Configuration (`appsettings.json`)

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=MSG_BlazorApp;Username=postgres;Password=changeme"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft.AspNetCore": "Warning",
        "Microsoft.EntityFrameworkCore": "Warning"
      }
    },
    "WriteTo": [
      { "Name": "Console" },
      {
        "Name": "File",
        "Args": {
          "path": "./Logs/app-.txt",
          "rollingInterval": "Day",
          "retainedFileCountLimit": 7,
          "fileSizeLimitBytes": 10485760,
          "rollOnFileSizeLimit": true
        }
      }
    ],
    "Enrich": ["FromLogContext", "WithMachineName"]
  },
  "Seed": {
    "AdminEmail": "admin@app.com",
    "AdminPassword": "Admin@123456!"
  },
  "Identity": {
    "Password": {
      "RequiredLength": 8,
      "RequireNonAlphanumeric": true,
      "RequireUppercase": true,
      "RequireLowercase": true,
      "RequireDigit": true
    }
  }
}
```

---

## 9. Testing Strategy

**Framework:** xUnit + Moq + FluentAssertions + FluentValidation.TestHelper

### Packages

| Package | Purpose |
|---------|---------|
| `xunit` | Test framework |
| `xunit.runner.visualstudio` | VS runner integration |
| `Moq` | Mock creation |
| `FluentAssertions` | Readable assertions |
| `FluentValidation.TestHelper` | `TestValidate()` helpers |
| `Microsoft.AspNetCore.Identity` | Required to mock UserManager/SignInManager |

### Scope

| Tested | Not tested |
|--------|-----------|
| Application services (happy + error paths) | EF Core / Infrastructure |
| FluentValidation validators | Blazor UI components |
| `ServiceResult` return values | Identity internals |
| Auth flows (login, register, forgot, reset) | SeedDataService |

### `MockHelpers.cs`

Centralizes `UserManager`, `SignInManager`, and `RoleManager` mock construction. These are concrete classes — all unused constructor dependencies passed as `null`.

### Test Patterns

- **Service tests:** Arrange mocks → Act on service → Assert `ServiceResult` via `FluentAssertions`
- **Validator tests:** `validator.TestValidate(model)` → `ShouldHaveValidationErrorFor` / `ShouldNotHaveValidationErrorFor` (FluentValidation.TestHelper — Context7 confirmed)

---

## 10. Non-Functional Decisions

| Concern | Decision |
|---------|---------|
| Email | `IEmailSender` stub (console logger). Real provider wired later. |
| Avatar storage | Local `wwwroot/avatars/` (v1). Swap to CDN URL without schema change. |
| Dark mode | Not in v1. MudBlazor `MudThemeProvider` supports it — add via theme toggle later. |
| Multi-tenancy | Not in v1. Single tenant. |
| API exposure | Not in v1. Contracts layer is the seam — add a Web API project referencing Contracts later. |
| WASM / Client project | Not in v1. `InteractiveServer` used throughout. Auto/WASM upgrade path preserved by the Blazor Web App model. |

---

## 11. Project Files To Create

| File / Folder | Purpose |
|---------------|---------|
| `MSG.BlazorApp.slnx` | Visual Studio blank solution |
| `CLAUDE.md` | AI assistant context and conventions |
| `README.md` | Project overview and setup guide |
| `.claude/memory/` | Claude memory bank |
| `docs/architecture/` | Architecture decision records |
| `Logs/` | Serilog output (git-ignored) |
| `src/*/DependencyInjection/` | Per-project DI extension methods |
