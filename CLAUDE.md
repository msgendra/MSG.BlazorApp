# MSG.BlazorApp - Claude Code Guide

## Project
.NET 10 MudBlazor Admin app. Clean Architecture. PostgreSQL via EF Core. ASP.NET Core Identity.

## Run
```powershell
dotnet run --project src/MSG.BlazorApp.Web
```

## Test
```powershell
dotnet test MSG.BlazorApp.slnx
```

## Migrations
```powershell
dotnet ef migrations add <Name> --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

## Branching
Always create a new branch before starting any new feature or non-trivial change:
```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" checkout -b feature/<short-name>
```
Never develop directly on `master`. Branch from `master`, commit there, then merge/PR back.

## After Every Feature or Change
After creating or updating any feature, always:
1. Add or update unit tests covering the new/changed behaviour
2. Build: `dotnet build MSG.BlazorApp.slnx`
3. Run tests: `dotnet test MSG.BlazorApp.slnx`
Report build and test results before considering the task done.

## Critical Rules
- No global render mode — per-page `@rendermode @(new InteractiveServerRenderMode())`
- `AddIdentity<ApplicationUser, ApplicationRole>()` — never AddDefaultIdentity
- `AddCascadingAuthenticationState()` in Program.cs — no wrapper component
- All services return `ServiceResult<T>` — no exceptions to UI
- FluentValidation in Blazor via Blazored.FluentValidation (`<FluentValidationValidator />`)
- Table names strip AspNet prefix (Users, Roles, UserRoles, UserClaims, UserLogins, UserTokens, RoleClaims)
- `UseAuthentication()` / `UseAuthorization()` NOT needed — cascading auth state handles it
- **All list pages use server-side pagination (`MudTable.ServerData`) by default** — never use client-side `Items=` unless explicitly requested for a specific page
- **Forms with MustAsync validators**: use `OnSubmit` + `<FluentValidationValidator @ref="_v" />` + `if (!await _v.ValidateAsync()) return;` — `OnValidSubmit` races against the async task and lets the first submit through
- **int FK dropdowns**: add disabled `<MudSelectItem T="int" Value="0">` as first option; validate with `NotEqual(0).WithMessage(_ => localizer["Validation.SelectionRequired"])` not `GreaterThan(0)`
- **EF query filter matching**: any `AuditableEntity` with a non-nullable FK to a `SoftDeletableEntity` must add `HasQueryFilter(m => !m.Parent.IsDeleted)` to avoid EF warning and orphaned-row reads

## Layer Dependencies
Domain <- Contracts <- Application <- Infrastructure <- Web
Tests -> Application, Infrastructure, Domain, Contracts

## Default Admin
Email: admin@msgapp.com | Password: Admin@123456 (configurable under Seed in appsettings.json)

## Localization

- Shared resource pattern: marker class `SharedResource` in `MSG.BlazorApp.Contracts.Localization` — **no** `ResourcesPath` in `AddLocalization()` (incompatible with this pattern)
- `.resx` files live in `src/MSG.BlazorApp.Contracts/Localization/` as `EmbeddedResource` (`EnableDefaultEmbeddedResourceItems=false`)
- Supported cultures: `SupportedCultures.All = ["es", "en-US"]`, default `"es"` — defined in `SupportedCultures.cs` (Contracts)
- Middleware: `UseRequestLocalization` with `CookieRequestCultureProvider` only (all other providers cleared)
- Cookie format: `.AspNetCore.Culture=c%3D{culture}%7Cuic%3D{culture}` — set/read via `window.blazorCulture` JS interop in `App.razor`
- Culture changes require `Navigation.NavigateTo(uri, forceLoad: true)` so middleware re-reads the cookie on a new HTTP request
- **All user-facing strings** go in the shared `.resx` files. Key namespaces: `Common.*`, `Auth.*`, `Nav.*`, `Dashboard.*`, `Users.*`, `Profile.*`, `Settings.*`, `Errors.*`, `Msg.*` (notifications), `Validation.*` (custom FluentValidation messages only)
- **Inject in Blazor**: `[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;` in `.razor.cs` code-behind; add required usings (`Microsoft.Extensions.Localization`, `MSG.BlazorApp.Contracts.Localization`)
- **FluentValidation display names**: add `[Display(Name = "Common.FieldKey")]` data annotation to every property on request classes; `ValidatorOptions.Global.DisplayNameResolver` in `Program.cs` resolves the key via `IStringLocalizerFactory` (singleton captured after `builder.Build()`)
- **FluentValidation built-in messages** (NotEmpty, MinLength, etc.) auto-translate via `CultureInfo.CurrentUICulture` — no extra work needed
- **Custom validator messages** use the lambda form: `.WithMessage(x => localizer["Validation.Key"])` — never string interpolation
- `AdminLayout.OnInitializedAsync` sets the culture cookie from the user's `UserSettingsDto.CultureCode` after every login — this keeps the cookie in sync with the DB
- Language display names (`"Español"`, `"English"`) are intentionally hardcoded — users must always be able to find their language regardless of current locale
- Brand name `"MSG Admin"` in `AdminLayout.razor` is intentionally not localized

## MudBlazor 9.x Notes
- `ShowMessageBoxAsync` (not ShowMessageBox)
- `Gutters="false"` on MudToolBar (not DisableGutters)
- `@rendermode @(new InteractiveServerRenderMode())` (shorthand InteractiveServer may not resolve)
- `IMudDialogInstance` for dialog CascadingParameter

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

## Claude Code Terminal Rules
- Achieve multi-step goals using a single, direct tool call instead of chaining commands or splitting them into separate steps.
- NEVER use operators like `&&`, `;`, `||`, or `|` — they trigger security blocks.
- To execute tasks in specific directories, use tool-native path flags instead of `cd`:
  - Git: `git -C "G:\Development\Personal\Projects\MSG.BlazorApp" <command>`
  - NPM: `npm --prefix <path> <command>`
  - Dotnet: `dotnet <command> <path-to-csproj-or-sln>`
- Always provide the full absolute path in flags to prevent path resolution overhead.
