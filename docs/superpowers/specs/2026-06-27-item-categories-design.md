# Item Categories — Design Spec
**Date:** 2026-06-27  
**Branch:** feature/soft-delete (extend in place)  
**Status:** Approved

---

## Overview

Add full CRUD management for `ItemCategory` under a new **Catalog** section in the admin nav. The entity already exists in the domain and database (migration applied). This spec covers the Application, Infrastructure, and Web layers only.

---

## Entity (existing)

```csharp
// MSG.BlazorApp.Domain.Entities.ItemCategory
public class ItemCategory : SoftDeletableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
}
```

Inherits audit fields (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`) and soft-delete fields (`IsDeleted`, `DeletedAt`, `DeletedBy`) from `SoftDeletableEntity`. The EF global query filter already excludes soft-deleted rows. The audit interceptor already captures all changes.

---

## Layer Breakdown

### Contracts (`MSG.BlazorApp.Contracts/ItemCategories/`)

| File | Purpose |
|---|---|
| `ItemCategoryDto.cs` | Read-only projection for list and edit load |
| `CreateItemCategoryRequest.cs` | Create form model with `[Display]` annotations |
| `UpdateItemCategoryRequest.cs` | Edit form model with `[Display]` annotations |
| `PagedItemCategoryRequest.cs` | Pagination + filter parameters passed from `ServerData` |

**`ItemCategoryDto` fields:** `Id`, `Name`, `Description`, `ImageUrl`, `CreatedAt`, `CreatedBy`.

**`CreateItemCategoryRequest` fields:** `Name` (required), `Description` (optional), `ImageUrl` (optional).

**`UpdateItemCategoryRequest` fields:** `Id`, `Name`, `Description`, `ImageUrl`.

**`PagedItemCategoryRequest` fields:** `Page`, `PageSize`, `SortLabel`, `SortAscending`, `Search`.

All request properties carry `[Display(Name = "ItemCategories.FieldKey")]` for FluentValidation display name resolution.

---

### Application (`MSG.BlazorApp.Application/`)

**Interface:** `Interfaces/IItemCategoryService.cs`

```csharp
Task<ServiceResult<PagedResult<ItemCategoryDto>>> GetPagedAsync(PagedItemCategoryRequest request, CancellationToken ct = default);
Task<ServiceResult<ItemCategoryDto>> GetByIdAsync(int id, CancellationToken ct = default);
Task<ServiceResult> CreateAsync(CreateItemCategoryRequest request, CancellationToken ct = default);
Task<ServiceResult> UpdateAsync(UpdateItemCategoryRequest request, CancellationToken ct = default);
Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
```

`PagedResult<T>` is the existing wrapper (`Items`, `TotalCount`).

**Validators:** `Validators/CreateItemCategoryRequestValidator.cs` and `UpdateItemCategoryRequestValidator.cs`

- `Name`: `NotEmpty`, `MaximumLength(200)`
- `Description`: `MaximumLength(1000)` when not empty
- `ImageUrl`: must be a valid absolute URI when not empty; custom message via localizer lambda

---

### Infrastructure (`MSG.BlazorApp.Infrastructure/`)

**Service:** `Services/ItemCategoryService.cs`

- Injected via `IDbContextFactory<AppDbContext>` — creates a fresh context per method call
- All list queries use `AsNoTracking()`
- `OperationCanceledException` is always rethrown, never wrapped in `ServiceResult.Fail`
- Delete calls `db.ItemCategories.Remove(entity)` — the soft-delete EF interceptor converts this to `UPDATE ... SET IsDeleted=true` automatically
- `GetPagedAsync` applies `Where(x => x.Name.Contains(search))` when search is non-empty, then `OrderBy`/`OrderByDescending` based on `SortLabel` + `SortAscending`, then `Skip`/`Take`

**Registration:** Add `services.AddScoped<IItemCategoryService, ItemCategoryService>()` in `InfrastructureServiceExtensions.cs`.

---

### Web (`MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/`)

#### List page — `ItemCategoryList.razor` + `.razor.cs`

- Route: `/catalog/item-categories`
- `@rendermode @(new InteractiveServerRenderMode())`
- `@attribute [Authorize(Roles = "Admin,Manager")]`
- Layout: full-height `d-flex flex-column` wrapper, `MudPaper` with filter row + table
- **Filters:** `MudGrid` with `MudItem` columns — search `MudTextField` (debounced 400 ms, calls `_table.ReloadServerData()`)
- **Table:** `MudTable` with `ServerData="ServerReload"`, `Dense`, `Hover`, `FixedHeader`, `FixedFooter`
- **Columns:** Thumbnail | Name | Description | Created At | Actions
- **Thumbnail cell:** `<img>` at 48×48, `object-fit: cover`, `border-radius: 4px`. Fallback when `ImageUrl` is null: `<MudIcon Icon="@Icons.Material.Filled.Category" />`.
- **Actions column:** Edit icon (`Icons.Material.Filled.Edit`) + Delete icon (`Icons.Material.Filled.Delete`, `Color.Error`)
- **Toolbar:** "New Category" `MudButton` (`Color.Primary`, `Variant.Filled`, add icon) top-right
- **Delete:** `ShowMessageBoxAsync` confirmation; on confirm calls `DeleteAsync`, shows snackbar, calls `_table.ReloadServerData()`
- **Dialogs:** reload table on `result is { Canceled: false }`

#### Create dialog — `ItemCategoryCreateDialog.razor` + `.razor.cs`

- `[CascadingParameter] IMudDialogInstance MudDialog`
- `EditForm` + `FluentValidationValidator` + `OnValidSubmit`
- Fields: Name (`MudTextField`), Description (`MudTextField Lines="3"`), Image URL (`MudTextField`)
- Submit button disabled while `_loading`; loading flag reset in `try/finally`
- On success: `Notification.ShowSuccess(...)`, `MudDialog.Close(DialogResult.Ok(true))`

#### Edit dialog — `ItemCategoryEditDialog.razor` + `.razor.cs`

- `[Parameter] public int CategoryId { get; set; }`
- `OnInitializedAsync` loads via `GetByIdAsync(CategoryId)` and populates `UpdateItemCategoryRequest`
- Shows `MudProgressCircular` while loading; `MudAlert Severity.Error` on load failure
- Same form fields as Create dialog
- On success: `Notification.ShowSuccess(...)`, `MudDialog.Close(DialogResult.Ok(true))`

---

### Navigation

Add a **Catalog** section to `NavMenu.razor` above or below the existing Audit section:

```razor
<MudNavGroup Title="@L["Nav.Catalog"]" Icon="@Icons.Material.Filled.Storefront" Expanded="false">
    <MudNavLink Href="/catalog/item-categories" Icon="@Icons.Material.Filled.Category">
        @L["Nav.ItemCategories"]
    </MudNavLink>
</MudNavGroup>
```

---

## Localization Keys

Add to both `SharedResource.resx` (es) and `SharedResource.en-US.resx` (en-US):

| Key | ES | EN |
|---|---|---|
| `Nav.Catalog` | Catálogo | Catalog |
| `Nav.ItemCategories` | Categorías | Item Categories |
| `ItemCategories.Title` | Categorías de Ítems | Item Categories |
| `ItemCategories.NewCategory` | Nueva Categoría | New Category |
| `ItemCategories.CreateTitle` | Crear Categoría | Create Category |
| `ItemCategories.EditTitle` | Editar Categoría | Edit Category |
| `ItemCategories.ColumnThumbnail` | Imagen | Image |
| `ItemCategories.ColumnName` | Nombre | Name |
| `ItemCategories.ColumnDescription` | Descripción | Description |
| `ItemCategories.ColumnCreatedAt` | Creado | Created |
| `ItemCategories.ColumnActions` | Acciones | Actions |
| `ItemCategories.SearchPlaceholder` | Buscar por nombre... | Search by name... |
| `ItemCategories.Name` | Nombre | Name |
| `ItemCategories.Description` | Descripción | Description |
| `ItemCategories.ImageUrl` | URL de Imagen | Image URL |
| `ItemCategories.DeleteConfirmTitle` | Eliminar Categoría | Delete Category |
| `ItemCategories.DeleteConfirmMessage` | ¿Eliminar "{0}"? Esta acción no se puede deshacer. | Delete "{0}"? This action cannot be undone. |
| `ItemCategories.LoadError` | No se pudo cargar la categoría. | Could not load the category. |
| `Msg.CategoryCreated` | Categoría creada correctamente. | Category created successfully. |
| `Msg.CategoryUpdated` | Categoría actualizada correctamente. | Category updated successfully. |
| `Msg.CategoryDeleted` | Categoría eliminada correctamente. | Category deleted successfully. |

---

## Tests

**File:** `tests/MSG.BlazorApp.Tests/ItemCategories/ItemCategoryServiceTests.cs`

| Test | Assertion |
|---|---|
| `GetPagedAsync_ReturnsCorrectPage` | Page 0 size 2 of 5 seeded records returns 2 items, TotalCount = 5 |
| `GetPagedAsync_FiltersByName` | Search "foo" returns only matching records |
| `GetByIdAsync_ReturnsDto` | Known ID returns correct DTO |
| `GetByIdAsync_NotFound_ReturnsFail` | Unknown ID returns `ServiceResult.Fail` |
| `CreateAsync_PersistsEntity` | After create, entity exists in DB with correct fields |
| `UpdateAsync_MutatesEntity` | After update, entity fields reflect new values |
| `UpdateAsync_NotFound_ReturnsFail` | Unknown ID returns `ServiceResult.Fail` |
| `DeleteAsync_SoftDeletes` | After delete, `IsDeleted = true`; row still exists in DB (query via `IgnoreQueryFilters`) |
| `DeleteAsync_NotFound_ReturnsFail` | Unknown ID returns `ServiceResult.Fail` |

Uses `TestDbContextFactory` (existing helper). Each test seeds its own data in `OnInitializedAsync`-style setup.

---

## Access Control

`[Authorize(Roles = "Admin,Manager")]` on the list page. Dialogs inherit — no separate attribute needed.

> **Note:** Role strings are temporarily hardcoded. A dynamic feature-permissions manager will replace these once built. See memory entry `project_permissions_manager.md`.

---

## Out of Scope

- Image upload (URL input only; file upload deferred)
- Linking `ItemCategory` to other entities (Items, Products) — future feature
- Feature-permissions manager — separate planned feature
