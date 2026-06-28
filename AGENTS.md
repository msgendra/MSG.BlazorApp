# MSG.BlazorApp — Agent Guide

.NET 10 MudBlazor Admin app. Clean Architecture. PostgreSQL via EF Core. ASP.NET Core Identity.

**Before changing code, read** `.claude/memory/MEMORY.md` — it indexes per-topic rule files with full detail. This file is the quick-reference overlay; the memory files are the source of truth.

## Essential Commands

```powershell
# Run
dotnet run --project src/MSG.BlazorApp.Web

# Test (always after any change)
dotnet test MSG.BlazorApp.slnx

# Migrations
dotnet ef migrations add <Name> --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web

# User secrets (never commit real credentials)
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "..." --project src/MSG.BlazorApp.Web
dotnet user-secrets set "Seed:AdminPassword" "..." --project src/MSG.BlazorApp.Web
dotnet user-secrets set "Email:SendGrid:ApiKey" "..." --project src/MSG.BlazorApp.Web
```

## Branch Rule

Always branch from `master`. Never commit directly to master.
```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" checkout -b feature/<short-name>
```

## Layer Architecture

```
Domain <- Contracts <- Application <- Infrastructure <- Web
Tests   -> Domain, Contracts, Application, Infrastructure
```

- **Domain**: Entities, interfaces (`IAuditableEntity`). Zero EF/HTTP deps. Uses `FrameworkReference` to `Microsoft.AspNetCore.App` for `IdentityUser`/`IdentityRole`.
- **Contracts**: DTOs, `ServiceResult<T>`, `PagedResult<T>`, `SharedResource` marker, `.resx` files.
- **Application**: Service interfaces (`I*Service`), FluentValidation validators. No implementations. Marker class `ApplicationAssemblyMarker` for assembly scanning.
- **Infrastructure**: EF Core `AppDbContext`, Identity, all service implementations, Hangfire, email providers.
- **Web**: Blazor pages, layouts, `Program.cs`. Composes all layers via `builder.AddWebServices()` + `services.AddApplicationServices()` + `services.AddInfrastructureServices(configuration)`.

## CRITICAL Architecture Rules

- **All services return `ServiceResult<T>`** — never throw exceptions to UI.
- **`AddIdentity<ApplicationUser, ApplicationRole>()`** — never `AddDefaultIdentity`.
- **`AddCascadingAuthenticationState()` in `Program.cs`** — no `<CascadingAuthenticationState>` wrapper component.
- **`UseAuthentication()` + `UseAuthorization()` ARE required** in `Program.cs` (after `UseStaticFiles()`, before `UseAntiforgery()`). Without them, Identity cookie is never read → all users appear anonymous.
- **`IDbContextFactory<AppDbContext>` + `ServiceLifetime.Scoped`** — never `AddDbContext`. Blazor circuits share a single scope; the factory creates a fresh context per service call. Scoped lifetime (not default Singleton) because `AppDbContext` takes `ICurrentUserService` (scoped).
- **`AsNoTracking()` for all list reads** — fixes `DbUpdateConcurrencyException` from stale `ConcurrencyStamp` in circuit-scoped tracking.
- **`OperationCanceledException` must be rethrown** by services (never swallowed into `ServiceResult.Fail`). `MudTable.ServerData` catches it silently and returns empty data.

## MudBlazor 9.x Quirks

| Old | Current |
|-----|---------|
| `ShowMessageBox(...)` | `ShowMessageBoxAsync(...)` |
| `DisableGutters="true"` | `Gutters="false"` |
| `MudDialogInstance` | `IMudDialogInstance` |
| `@rendermode InteractiveServer` | `@rendermode @(new InteractiveServerRenderMode())` |

- **Provider placement**: `AdminLayout` has all 4 providers (`MudThemeProvider`, `MudPopoverProvider`, `MudDialogProvider`, `MudSnackbarProvider`). Auth pages (`AuthLayout`) only get `MudThemeProvider` — interactive auth pages add their own `<MudSnackbarProvider />`. Never duplicate `<MudPopoverProvider/>`.
- **No global render mode** — per-page `@rendermode @(new InteractiveServerRenderMode())`. Dialog components inherit from hosting page (no `@rendermode`).
- **All list pages use `MudTable.ServerData`** (server-side pagination). Never `Items=` unless explicitly requested.
- **Snackbar**: Inject `INotificationService` (project wrapper), never `ISnackbar` directly.
- **Date pickers**: Always use `DatePickerHelper.Format` + `CultureInfo.CurrentUICulture`. `MudDateRangePicker` `DateRangeChanged` fires `null` on clear — guard with `range ?? new DateRange(null, null)`.

## Code-Behind Pattern (Enforced)

**Zero `@code` or `@inject` in `.razor` files.** Every component with logic uses a `.razor.cs` partial class:
- `[Inject]` as private properties — never `@inject`
- `[Parameter]` must be `public`; `[CascadingParameter]` / `[SupplyParameterFromQuery]` may be `private`
- `_Imports.razor` usings do NOT apply to `.razor.cs` — add explicit `using` statements
- Key namespaces: `Microsoft.AspNetCore.Components`, `Microsoft.JSInterop`, `MudBlazor`, `Microsoft.Extensions.Localization`, `MSG.BlazorApp.Contracts.Localization`

## FluentValidation Patterns

- Use `<EditForm>` + `<FluentValidationValidator />` — never `MudForm`.
- `For="@(() => _model.Property)"` on every `MudTextField` for field-level errors.
- `[Display(Name = "Resx.Key")]` on every request DTO property. Resolved by `ValidatorOptions.Global.DisplayNameResolver`.
- Custom messages use lambda: `.WithMessage(x => localizer["Validation.Key"])` — never string interpolation.
- **MustAsync + When split**: Async uniqueness check must be in a **separate `RuleFor` chain** from sync rules (`.When()` at the end applies to ALL preceding rules in the same chain).
- Tests for validators with `MustAsync` rules must use `TestValidateAsync` — sync `TestValidate` throws.

## Localization

- Default culture: `"es"`. Supported: `["es", "en-US"]`.
- Shared resource pattern: marker class `SharedResource` in `MSG.BlazorApp.Contracts.Localization`. `AddLocalization()` with **no** `ResourcesPath`.
- `.resx` files in `src/MSG.BlazorApp.Contracts/Localization/` as `EmbeddedResource` (`EnableDefaultEmbeddedResourceItems=false`). Only `SharedResource.resx` (Spanish) + `SharedResource.en-US.resx`.
- **Cookie only**: `CookieRequestCultureProvider` exclusively (all other providers cleared).
- Cookie format: `.AspNetCore.Culture=c%3D{culture}%7Cuic%3D{culture}` — set/read via `window.blazorCulture` JS interop in `App.razor`.
- **Culture change flow**: Save to DB → `window.blazorCulture.set(value)` JS interop → `Navigation.NavigateTo(uri, forceLoad: true)`.
- Per-user culture: `AdminLayout.OnInitializedAsync` sets cookie from `UserSettingsDto.CultureCode`.
- Inject localizer: `[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;` in `.razor.cs` code-behind.
- **All user-facing strings** go in the shared `.resx` files. Key namespaces: `Common.*`, `Auth.*`, `Nav.*`, `Dashboard.*`, `Users.*`, `Profile.*`, `Settings.*`, `Errors.*`, `Msg.*` (notifications), `Validation.*` (custom FluentValidation messages only).
- **FluentValidation display names**: add `[Display(Name = "Common.FieldKey")]` data annotation to every property on request classes; `ValidatorOptions.Global.DisplayNameResolver` in `Program.cs` resolves the key via `IStringLocalizerFactory` (singleton captured after `builder.Build()`).
- **FluentValidation built-in messages** (NotEmpty, MinLength, etc.) auto-translate via `CultureInfo.CurrentUICulture` — no extra work needed.
- Language display names (`"Español"`, `"English"`) are intentionally hardcoded — users must always be able to find their language regardless of current locale.
- Brand name `"MSG Admin"` in `AdminLayout.razor` is intentionally not localized.

## Features (Quick Reference)

| Feature | Key Files / Patterns | Doc |
|---------|---------------------|-----|
| **Auth** | Custom login via `POST /auth/perform-login` with data protection token. `UseAuthentication/Authorization` in Program.cs. | `.claude/memory/dotnet-architecture.md` |
| **Background Jobs** | Hangfire + PostgreSQL (hangfire schema). Dashboard at `/jobs` (Admin only). Inject `IBackgroundJobService`. Jobs with DB access need `IDbContextFactory`. | `.claude/memory/project_background_jobs.md` |
| **Email** | Fluid/Liquid templates. SMTP/SendGrid providers (`Email:Provider`). `IEmailJobService` → Hangfire. Welcome email sends reset-password link. | `.claude/memory/project_email_service.md` |
| **Soft Delete** | `ISoftDeletableEntity` → global query filter + EF `SaveChangesAsync` intercept. Converts `Deleted` → `Modified` + sets `IsDeleted`. | `.claude/memory/project_item_categories.md` |
| **Audit Log** | `SaveChangesAsync` override captures JSONB before/after. `[AuditIgnore]` skips properties. Shows only changed properties on Update. | `.claude/memory/project_audit_log.md` |
| **Permissions** | `PermissionPolicyProvider` + `PermissionAuthorizationHandler`. Claims-based, not role-based for granular actions. | code in `Web/Authorization/` + `Infrastructure/Services/PermissionService.cs` |
| **User Profile** | Tabbed page at `/profile`. Avatar stored in `wwwroot/uploads/avatars/`. `IBrowserFile` → `Stream` before passing to service (Clean Architecture boundary). | `.claude/memory/project_user_profile.md` |
| **Item Categories** | CRUD with image upload (`wwwroot/uploads/ItemCategories/`). Name uniqueness via `MustAsync`. `MultimediaUpload` shared component (Button + DropZone modes). | `.claude/memory/project_item_categories.md` |

## Test Patterns

- `TestDbContextFactory` concrete class — **never** `Mock<IDbContextFactory<AppDbContext>>` (Moq returns null for `CreateDbContextAsync`).
- Use `TestValidateAsync` for validators with `MustAsync` rules.
- All tests in `tests/MSG.BlazorApp.Tests/`. Framework: xUnit + Moq + FluentAssertions.
- After every change: add/update tests → `dotnet build MSG.BlazorApp.slnx` → `dotnet test MSG.BlazorApp.slnx`.
- Report build and test results before considering the task done.

## Terminal Rules (PowerShell)

- No `&&`, `;`, `||`, `|` operators (trigger security blocks).
- Use tool-native path flags, never `cd`:
  - `git -C "G:\Development\Personal\Projects\MSG.BlazorApp" <command>`
  - `dotnet <command> <path-to-csproj-or-sln>`
- Always use full absolute paths.

## Default Admin

Email: admin@msgapp.com | Password: Admin@123456 (configurable under Seed in appsettings.json)

## Data Privacy

- Mark PII with `[PersonalData]` on `ApplicationUser`.
- Never reveal account existence in error messages (ForgotPassword pattern).
- Password: 8+ chars, 3 of 4 character types, lockout after 5 failures, 8h sliding cookie.
- Secrets via User Secrets (dev) or env vars (prod). Never `appsettings.Production.json` for real credentials.
- `appsettings.json` placeholders only.

## Additional Architecture Rules

- **Table names strip AspNet prefix**: Users, Roles, UserRoles, UserClaims, UserLogins, UserTokens, RoleClaims.
- **Forms with MustAsync validators**: use `OnSubmit` + `<FluentValidationValidator @ref="_v" />` + `if (!await _v.ValidateAsync()) return;` — `OnValidSubmit` races against the async task and lets the first submit through.
- **int FK dropdowns**: add disabled `<MudSelectItem T="int" Value="0">` as first option; validate with `NotEqual(0).WithMessage(_ => localizer["Validation.SelectionRequired"])` not `GreaterThan(0)`.
- **EF query filter matching**: any `AuditableEntity` with a non-nullable FK to a `SoftDeletableEntity` must add `HasQueryFilter(m => !m.Parent.IsDeleted)` to avoid EF warning and orphaned-row reads.

## Memory & Rules

All project rules and knowledge are in `.claude/memory/`. Read `.claude/memory/MEMORY.md` at the start of any session to find the relevant rule file before making decisions.
- `.claude/memory/dotnet-architecture.md` — project info, architecture, DI, IDbContextFactory, CancellationToken, patterns
- `.claude/memory/frontend-styling.md` — MudBlazor components, date picker standard, conventions
- `.claude/memory/data-privacy.md` — secrets, security, data protection
- `.claude/memory/localization.md` — shared resource pattern, culture cookie, resx key namespaces
- `.claude/memory/project_user_profile.md` — user profile feature details
- `.claude/memory/project_audit_log.md` — entity-change history feature details
- `.claude/memory/project_background_jobs.md` — Hangfire jobs, IBackgroundJobService, Serilog suppression
- `.claude/memory/project_email_service.md` — email templates, SMTP/SendGrid, welcome email token flow
- `.claude/memory/feedback_test_after_feature.md` — test/build rule after every change
- `.claude/memory/project_item_categories.md` — soft delete, image file storage (wwwroot/uploads/), MultimediaUpload component (EnableReorder gallery), FluentValidation MustAsync pattern
- `.claude/memory/project_items_catalog.md` — Currency/Item/ItemMultimedia entities, MediaUploadItem UI model, EF query filter matching, unified create/edit form pattern
