# Languages Admin Feature — Design Spec

Date: 2026-07-24

## Summary

Add a new "Languages" admin catalog feature, mirroring the existing "Currencies" feature end-to-end (entity, EF config, DTOs, service, list page, nav entry, seed data, localization, tests), with one deliberate deviation: a single combined create/edit dialog instead of two separate dialog components.

## Entity & Data

- New entity `Language : AuditableEntity` (hard delete, same base class as `Currency` — not soft-deletable).
  - `Id` (int, PK)
  - `Name` (string, max length 100, required)
  - `Code` (string, max length 10, required — e.g. `es`, `en`, `es-mx`)
  - `IsEnabled` (bool, default true)
- EF Core fluent config added inline in `AppDbContext.OnModelCreating` (this codebase does not use separate `IEntityTypeConfiguration<T>` classes):
  ```csharp
  builder.Entity<Language>(e =>
  {
      e.ToTable("Languages");
      e.Property(l => l.Name).HasMaxLength(100).IsRequired();
      e.Property(l => l.Code).HasMaxLength(10).IsRequired();
      e.HasIndex(l => l.Name).IsUnique();
      e.HasIndex(l => l.Code).IsUnique();
  });
  ```
- `DbSet<Language> Languages => Set<Language>();` added to `AppDbContext`.
- New EF Core migration `AddLanguages` (via `dotnet ef migrations add AddLanguages --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`).
- No `HasQueryFilter` needed (hard delete, not soft-deletable).
- No delete-blocked-by-reference check — nothing currently has a FK to `Language`.

## Permissions

- `AppFeatures.Languages = "Languages"` added as a new constant in `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs`.
- Added to the existing `"Catalog"` group alongside `ItemCategories`, `Items`, `Currencies`:
  ```csharp
  ["Catalog"] = [ItemCategories, Items, Currencies, Languages],
  ```
- Standard `View`/`Add`/`Edit`/`Delete` actions apply automatically (via `AppFeatures.Actions.All`), and the permissions admin screen/seed picks it up automatically since it iterates `AppFeatures.All`.

## Contracts (DTOs)

Folder: `src/MSG.BlazorApp.Contracts/Languages/`

- `LanguageDto`: `Id`, `Name`, `Code`, `IsEnabled`, `CreatedAt`, `CreatedBy` (init-only, mirrors `CurrencyDto`).
- `CreateLanguageRequest`: `Name`, `Code` (both `[Display(Name="Languages.FieldX")]`), `IsEnabled` (default true).
- `UpdateLanguageRequest`: same as Create plus `Id`.
- `PagedLanguageRequest`: `Page`, `PageSize` (default 25), `SortLabel`, `SortAscending` (default true), `Search`.

## Validators

Folder: `src/MSG.BlazorApp.Application/Validators/`

- `CreateLanguageRequestValidator` / `UpdateLanguageRequestValidator` : `AbstractValidator<T>`.
- Inject `IStringLocalizer<SharedResource>` + `ILanguageService`.
- `MustAsync` uniqueness checks on both `Name` (→ `NameExistsAsync`) and `Code` (→ `CodeExistsAsync`), each with its own localized message:
  - `Validation.LanguageNameAlreadyExists`
  - `Validation.LanguageCodeAlreadyExists`
- Auto-registered via existing assembly scan in `ApplicationServiceExtensions` — no manual DI wiring needed.

## Application Layer (Service)

`src/MSG.BlazorApp.Application/Interfaces/ILanguageService.cs`:

```csharp
Task<ServiceResult<PagedResult<LanguageDto>>> GetPagedAsync(PagedLanguageRequest request, CancellationToken ct);
Task<ServiceResult<IReadOnlyList<LanguageDto>>> GetEnabledAsync(CancellationToken ct);
Task<ServiceResult<LanguageDto>> GetByIdAsync(int id, CancellationToken ct);
Task<ServiceResult<LanguageDto>> CreateAsync(CreateLanguageRequest request, CancellationToken ct);
Task<ServiceResult> UpdateAsync(UpdateLanguageRequest request, CancellationToken ct);
Task<ServiceResult> DeleteAsync(int id, CancellationToken ct);
Task<bool> NameExistsAsync(string name, int? excludeId, CancellationToken ct);
Task<bool> CodeExistsAsync(string code, int? excludeId, CancellationToken ct);
```

`src/MSG.BlazorApp.Infrastructure/Services/LanguageService.cs` — mirrors `CurrencyService` exactly:

- Uses `IDbContextFactory<AppDbContext>` (`await using var db = await _dbFactory.CreateDbContextAsync(ct)`).
- Permission checks via `_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Languages, AppFeatures.Actions.X))` before Create/Update/Delete.
- `GetPagedAsync`: `AsNoTracking()`, search filter over Name/Code, `switch` on `SortLabel`, `Skip/Take`, wraps result in `ServiceResult<T>.Ok(...)`.
- Error handling: `catch (OperationCanceledException) { throw; }` then `catch (Exception ex) { return ServiceExecution.LogAndFail<T>(_logger, ex, nameof(Method)); }`.
- `DeleteAsync`: straightforward delete, no reference-blocking check.
- Private static `MapToDto` mapper.
- DI registration in `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`: `services.AddScoped<ILanguageService, LanguageService>();`

## Web (Blazor) — deviation from Currencies

Folder: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Languages/`

- `LanguageList.razor` (`@page "/catalog/languages"`) + `.razor.cs`: `MudTable` with server-side paging (`ServerReload`), search box, inline enable/disable `MudSwitch`, `AuthorizeView Policy="Permission:Languages.View/Add/Edit/Delete"` guards — same structure as `CurrencyList`.
- **`LanguageFormDialog.razor` + `.razor.cs`** — a single combined dialog (not separate Create/Edit dialogs like Currency):
  - `[Parameter] public int? LanguageId { get; set; }`
  - `LanguageId is null` → create mode: fresh `CreateLanguageRequest`, submit calls `ILanguageService.CreateAsync`.
  - `LanguageId is not null` → edit mode: loads existing `LanguageDto` in `OnInitializedAsync`, populates an `UpdateLanguageRequest`, submit calls `ILanguageService.UpdateAsync`.
  - Dialog title and submit button text conditioned on `LanguageId is null` (e.g. "New Language" vs "Edit Language").
  - Same `EditForm` + `<FluentValidationValidator @ref="_v" />` + `OnSubmit` + `if (!await _v.ValidateAsync()) return;` pattern used elsewhere (per project rule — `OnValidSubmit` is not used due to async validator race).
  - `IMudDialogInstance` cascading parameter, `INotificationService` for toasts, `IStringLocalizer<SharedResource>`.

### Nav Menu

`src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor` — new entry in the same group as Currencies:

```razor
<AuthorizeView Policy="Permission:Languages.View" Context="languagesCtx">
    <MudNavLink Href="/catalog/languages" Icon="@Icons.Material.Filled.Language" Match="NavLinkMatch.Prefix">
        @L["Nav.Languages"]
    </MudNavLink>
</AuthorizeView>
```

## Seed Data

`src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs`:

- New static seed list of `(Code, Name, IsEnabled)` tuples:
  | Name | Code | IsEnabled |
  |---|---|---|
  | Español | es | true |
  | English | en | true |
  | Portugues | pt | false |
  | Italiano | it | false |
  | Frances | fr | false |
  | Español MX | es-mx | false |
- `SeedLanguagesAsync()` method following the exact `SeedCurrenciesAsync` pattern: check existence by `Code` (`AnyAsync(l => l.Code == code)`), add if missing, single `SaveChangesAsync()` after the loop.
- Called from `SeedAsync()` alongside the existing seed calls (e.g. after `SeedCurrenciesAsync`).

## Localization

Add matching keys to both `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` (es) and `SharedResource.en-US.resx`:

- `Languages.*`: `Title`, `NewLanguage`, `CreateTitle`, `EditTitle`, `SearchPlaceholder`, `ColumnName`, `ColumnCode`, `ColumnEnabled`, `ColumnCreatedAt`, `ColumnActions`, `NoRecords`, `DeleteConfirmTitle`, `DeleteConfirmMessage`, `FieldName`, `FieldCode`, `FieldEnabled`, `LoadError`
- `Msg.LanguageCreated`, `Msg.LanguageUpdated`, `Msg.LanguageDeleted`
- `Validation.LanguageNameAlreadyExists`, `Validation.LanguageCodeAlreadyExists`
- `Nav.Languages`
- `Permissions.Feature.Languages`

## Testing

- `tests/MSG.BlazorApp.Tests/Services/LanguageServiceTests.cs` — mirrors `CurrencyServiceTests.cs`: paged results, search, `GetEnabledAsync` filtering, create, update, delete (no reference-block case needed), `NameExistsAsync`/`CodeExistsAsync` true/false with self-exclusion on update. Uses EF Core InMemory + existing `TestDbContextFactory` helper, mocked `ICurrentUserService` (permissions granted), xUnit + FluentAssertions.
- `tests/MSG.BlazorApp.Tests/Validators/LanguageRequestValidatorTests.cs` — mirrors `CurrencyRequestValidatorTests.cs`: empty/too-long/duplicate-name/duplicate-code/valid cases for both Create and Update validators, using `FluentValidation.TestHelper`.

## Out of Scope

- No soft delete / `IsDeleted` handling.
- No FK relationships from other entities to `Language` (none exist yet).
- No changes to existing Currency feature files beyond the patterns being mirrored.
