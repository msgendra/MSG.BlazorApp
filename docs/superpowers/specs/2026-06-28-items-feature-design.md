# Items Feature — Design Spec

**Date:** 2026-06-28  
**Status:** Approved  
**Scope:** Items catalog entity, Currency reference entity, ItemMultimedia gallery, CRUD pages

---

## Overview

Add a full Items catalog feature to the admin app. An Item has a name, description, price, an associated Currency, an associated ItemCategory, and a collection of multimedia files (ItemMultimedia). Currency is a new managed reference entity. CRUD for Items uses full pages (not dialogs). CRUD for Currency uses dialogs (consistent with ItemCategories). The existing `MultimediaUpload` shared component is extended to support drag-to-reorder gallery mode.

---

## Section 1 — Data Model

### Enum

**`MediaType`** — lives in `Domain/Enums/MediaType.cs`:
```csharp
public enum MediaType { Image, Video, Document, Audio }
```

### Entities

**`Currency`** extends `AuditableEntity` (not soft-deletable — `IsEnabled` serves deactivation; service validates no deletion if items reference it):

| Field | Type | Notes |
|---|---|---|
| Id | int | PK |
| Name | string | e.g. "US Dollar" |
| ISO | string | 3-char, unique (case-insensitive) |
| IsEnabled | bool | default true |

**`Item`** extends `SoftDeletableEntity` (consistent with `ItemCategory`):

| Field | Type | Notes |
|---|---|---|
| Id | int | PK |
| Name | string | required |
| Description | string? | — |
| CurrencyId | int | FK → Currency |
| Price | decimal | > 0 |
| CategoryId | int | FK → ItemCategory |
| Navigation | Currency, Category, ICollection\<ItemMultimedia\> | — |

`Item.FileUrl` is **not stored** on the entity. Cover image is derived at query time via projection from `ItemMultimedia` (IsPrimary first, then lowest DisplayOrder). This avoids denormalization complexity with no meaningful performance cost at this scale.

**`ItemMultimedia`** extends `AuditableEntity` (child records — explicit delete, no soft delete):

| Field | Type | Notes |
|---|---|---|
| Id | int | PK |
| ItemId | int | FK → Item |
| Name | string | required |
| Description | string? | — |
| FileUrl | string | relative URL, e.g. `/uploads/Items/abc123.jpg` |
| MediaType | MediaType | Image, Video, Document, Audio |
| DisplayOrder | int | 0-based, sequential |
| IsPrimary | bool | only one true per ItemId |

### EF Relationships

- `Item` → `Currency`: many-to-one, required FK, no cascade delete (service guards)
- `Item` → `ItemCategory`: many-to-one, required FK, no cascade delete
- `Item` → `ItemMultimedia`: one-to-many, cascade delete on hard delete (soft delete leaves children intact)

### Key Invariants

- Only one `ItemMultimedia` per `ItemId` may have `IsPrimary = true` — enforced in `SetPrimaryAsync` (clears others in same transaction)
- Cover image resolution order: IsPrimary=true → lowest DisplayOrder → null (no multimedia)
- `Currency.ISO` is unique case-insensitive across non-deleted records
- `Item.Name` is unique case-insensitive across non-deleted records

---

## Section 2 — Architecture / Layer Breakdown

### Domain (`MSG.BlazorApp.Domain`)

```
Enums/MediaType.cs
Entities/Currency.cs
Entities/Item.cs
Entities/ItemMultimedia.cs
```

### Contracts (`MSG.BlazorApp.Contracts`)

```
Currencies/CurrencyDto.cs
Currencies/CreateCurrencyRequest.cs
Currencies/UpdateCurrencyRequest.cs
Currencies/PagedCurrencyRequest.cs

Items/ItemDto.cs                        ← includes CoverImageUrl (projected), CategoryName, CurrencyISO,
                                           and IReadOnlyList<ItemMultimediaDto> Multimedia (empty [] in list
                                           queries; populated via Include in GetByIdAsync for the edit form)
Items/ItemMultimediaDto.cs
Items/CreateItemRequest.cs
Items/UpdateItemRequest.cs
Items/PagedItemRequest.cs
Items/AddItemMultimediaRequest.cs
Items/UpdateItemMultimediaRequest.cs
Items/ReorderItemMultimediaRequest.cs
```

Update `AppFeatures.cs`:
- Add `public const string Items = "Items";`
- Add `public const string Currencies = "Currencies";`
- Update `Groups["Catalog"] = [ItemCategories, Items, Currencies]`

### Application (`MSG.BlazorApp.Application`)

```
Interfaces/ICurrencyService.cs
Interfaces/IItemService.cs
Interfaces/IItemMultimediaService.cs

Validators/CreateCurrencyRequestValidator.cs
Validators/UpdateCurrencyRequestValidator.cs
Validators/CreateItemRequestValidator.cs
Validators/UpdateItemRequestValidator.cs
Validators/AddItemMultimediaRequestValidator.cs
```

**`IItemService`** — Item CRUD only:
```csharp
Task<ServiceResult<PagedResult<ItemDto>>> GetPagedAsync(int page, int pageSize, string? sortLabel, bool sortAscending, string? search, CancellationToken ct = default);
Task<ServiceResult<ItemDto>> GetByIdAsync(int id, CancellationToken ct = default);
Task<ServiceResult<ItemDto>> CreateAsync(CreateItemRequest request, CancellationToken ct = default);
Task<ServiceResult> UpdateAsync(UpdateItemRequest request, CancellationToken ct = default);
Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
Task<ServiceResult<bool>> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default);
```

**`IItemMultimediaService`** — file I/O + multimedia CRUD:
```csharp
Task<ServiceResult<string>> SaveFileAsync(Stream stream, string fileName, CancellationToken ct = default);
Task<ServiceResult<ItemMultimediaDto>> AddAsync(AddItemMultimediaRequest request, CancellationToken ct = default);
Task<ServiceResult> UpdateAsync(UpdateItemMultimediaRequest request, CancellationToken ct = default);
Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
Task<ServiceResult> ReorderAsync(int itemId, IEnumerable<(int id, int displayOrder)> order, CancellationToken ct = default);
Task<ServiceResult> SetPrimaryAsync(int multimediaId, int itemId, CancellationToken ct = default);
```

**`ICurrencyService`**:
```csharp
Task<ServiceResult<PagedResult<CurrencyDto>>> GetPagedAsync(int page, int pageSize, string? sortLabel, bool sortAscending, string? search, CancellationToken ct = default);
Task<ServiceResult<IReadOnlyList<CurrencyDto>>> GetEnabledAsync(CancellationToken ct = default);
Task<ServiceResult<CurrencyDto>> GetByIdAsync(int id, CancellationToken ct = default);
Task<ServiceResult<CurrencyDto>> CreateAsync(CreateCurrencyRequest request, CancellationToken ct = default);
Task<ServiceResult> UpdateAsync(UpdateCurrencyRequest request, CancellationToken ct = default);
Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
Task<ServiceResult<bool>> IsoExistsAsync(string iso, int? excludeId = null, CancellationToken ct = default);
```

### Infrastructure (`MSG.BlazorApp.Infrastructure`)

```
Services/CurrencyService.cs
Services/ItemService.cs
Services/ItemMultimediaService.cs     ← takes IWebHostEnvironment; files at /uploads/Items/{Guid:N}{ext}
```

`AppDbContext`:
- Add `DbSet<Currency> Currencies`
- Add `DbSet<Item> Items`
- Add `DbSet<ItemMultimedia> ItemMultimedia`
- Global soft-delete query filter on `Item` (same pattern as `ItemCategory`)

Register all three services in `InfrastructureServiceExtensions`.

### Web (`MSG.BlazorApp.Web`)

```
Components/Pages/Admin/Items/ItemList.razor[.cs]
Components/Pages/Admin/Items/ItemForm.razor[.cs]
Components/Pages/Admin/Currencies/CurrencyList.razor[.cs]
Components/Pages/Admin/Currencies/CurrencyCreateDialog.razor[.cs]
Components/Pages/Admin/Currencies/CurrencyEditDialog.razor[.cs]
Components/Shared/MultimediaUpload.razor[.cs]     ← extended (see Section 3)
```

Update `NavMenu.razor` — add Items and Currencies under the existing Catalog `MudNavGroup`.

---

## Section 3 — Page & Form Design

### ItemList (`/catalog/items`)

Server-side paginated `MudTable`, same structure as `ItemCategoryList`.

**Columns:** Thumbnail (48×48 cover image, fallback `Icons.Material.Filled.Inventory`), Name, Category, Price (`ISO Price` format, e.g. "USD 99.99"), Created, Actions (Edit / Delete).

- Search bar filters by Name
- **New Item** → `Navigation.NavigateTo("/catalog/items/new")`
- **Edit** → `Navigation.NavigateTo($"/catalog/items/{id}/edit")`
- **Delete** → `ShowMessageBoxAsync` confirm → soft delete → reload table

### ItemForm (`/catalog/items/new` and `/catalog/items/{Id:int}/edit`)

Two `@page` directives on one file. `[Parameter] public int? Id { get; set; }`.

`OnInitializedAsync`:
- Load enabled currencies (`ICurrencyService.GetEnabledAsync`) and all active categories for dropdowns
- If `Id` has value: `IItemService.GetByIdAsync` → populate `_model` + `_mediaItems`; title = "Edit Item"
- If `Id` set but item not found: redirect to `/catalog/items` with error snackbar
- If `Id` null: title = "New Item"

**Form layout** (`MudGrid`, two-column desktop / stacked mobile):

```
Left col (md=8):
  Name*
  Description (MudTextField, multiline Lines=3)
  Category* (MudSelect<int>)    Currency* (MudSelect<int>)
  Price* (MudNumericField<decimal>, Format="F2", Min=0.01)

Right col (md=4):
  MultimediaUpload (Multiple=true, Mode=DropZone, EnableReorder=true,
                    @bind-MediaItems="_mediaItems",
                    Accept=".jpg,.jpeg,.png,.webp,.gif,.mp4,.webm,.pdf,.docx,.mp3,.wav")

Bottom row:
  [Cancel]  [Save] (loading spinner)
```

**Save flow — Create:**
1. Validate form
2. Upload each `PendingFile` via `IItemMultimediaService.SaveFileAsync` → collect URLs; abort on first failure
3. `IItemService.CreateAsync` → get `ItemId`
4. `IItemMultimediaService.AddAsync` for each media item with `ItemId`
5. On partial multimedia failure: show error, redirect to `/catalog/items/{id}/edit` (user can retry)
6. On full success: snackbar + redirect to `/catalog/items/{id}/edit`

**Save flow — Update:**
1. Validate form
2. Delete `IsMarkedForDeletion` items via `IItemMultimediaService.DeleteAsync`
3. Upload new pending files → `IItemMultimediaService.AddAsync`
4. Update existing (not deleted) via `IItemMultimediaService.UpdateAsync`
5. `IItemService.UpdateAsync`
6. Snackbar success, stay on edit page

### MultimediaUpload — Extended Parameters

| Parameter | Type | Default | Purpose |
|---|---|---|---|
| `EnableReorder` | `bool` | `false` | Activates gallery mode with drag-to-reorder |
| `MediaItems` | `List<MediaUploadItem>` | — | Two-way bindable list (pending + existing) |
| `MediaItemsChanged` | `EventCallback<List<MediaUploadItem>>` | — | Fires on any list change |

**`MediaUploadItem`** (public class alongside the component, Web layer — UI concern):
```csharp
public sealed class MediaUploadItem
{
    public int? ExistingId { get; set; }
    public string? ExistingFileUrl { get; set; }
    public IBrowserFile? PendingFile { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsMarkedForDeletion { get; set; }
}
```

When `EnableReorder=true` the component renders a `MudDropContainer<MediaUploadItem>` with `AllowReorder=true` below the upload zone. Each card shows: thumbnail/type icon, Name field, MediaType select, star button (IsPrimary), delete button. `ItemDropped` renumbers `DisplayOrder` sequentially. Files added via upload are appended to `MediaItems`; first file auto-set as `IsPrimary=true` if list was empty.

Existing usages of `MultimediaUpload` (ItemCategory dialogs) are unaffected — they do not pass `EnableReorder`.

### CurrencyList (`/catalog/currencies`)

Server-side table. Columns: ISO, Name, Enabled (inline toggle), Created, Actions (Edit / Delete).
Create/Edit via dialogs (same pattern as ItemCategories — 3-field entity).
`IsEnabled` toggle fires `ICurrencyService.UpdateAsync` inline without opening a dialog.

---

## Section 4 — Error Handling & Edge Cases

| Scenario | Handling |
|---|---|
| File upload failure during Save | Abort early, show error — no partial records written |
| Partial multimedia save after item created | Show error + redirect to edit page so user can retry |
| Currency delete with active items | `DeleteAsync` checks `Items.AnyAsync` → `ServiceResult.Fail("Cannot delete currency with active items.")` |
| Soft-deleted category on existing item | Item retains FK; category dropdown filters `IsDeleted=false` via global query filter |
| Duplicate Item name | Async FluentValidation `MustAsync` rule, two-chain pattern |
| Duplicate Currency ISO | Async `MustAsync` rule, case-insensitive, excludes self on Update |
| IsPrimary conflict | `SetPrimaryAsync`: single transaction clears all, then sets target |
| Reorder affecting cover image | No action needed — cover is always derived at query time from `ItemMultimedia` |
| Bad edit URL (item not found) | Redirect to `/catalog/items` with error snackbar |
| Future hard-delete purge | `ItemMultimedia` cascades via EF `OnDelete(Cascade)`; physical files deleted beforehand |

---

## Section 5 — Testing Strategy

Unit tests only. `TestDbContextFactory` pattern. `TestValidateAsync` for all validators with `MustAsync` rules.

### Validator Tests

- `CreateItemRequestValidator`: required fields, max lengths, price > 0, async name uniqueness
- `UpdateItemRequestValidator`: same + three-arg `MustAsync` excludes self
- `CreateCurrencyRequestValidator`: Name/ISO required, ISO max 3 chars, async ISO uniqueness
- `UpdateCurrencyRequestValidator`: same + excludes self
- `AddItemMultimediaRequestValidator`: Name required, FileUrl required, DisplayOrder ≥ 0

### Service Tests

**`ItemServiceTests`**: GetPaged (search, sort, pagination), GetById (found/not found), Create (success, name conflict), Update (success, not found), Delete (soft delete), NameExists

**`ItemMultimediaServiceTests`**: Add (success), SetPrimaryAsync (clears others, sets target), ReorderAsync (sequential DisplayOrder), Delete (record removal)

**`CurrencyServiceTests`**: GetEnabled (IsEnabled=true only), Create (success, ISO conflict), Delete (success, blocked when referenced by items), IsoExists

### Not Tested

- Blazor component rendering (no bUnit)
- File I/O / `SaveFileAsync` (requires `IWebHostEnvironment`)
- Navigation flows

---

## Localization Key Namespaces

```
Items.*          — list page, form labels, messages
ItemMultimedia.* — gallery section labels
Currencies.*     — currency list/dialogs
Nav.Items        — sidebar link
Nav.Currencies   — sidebar link
```

---

## Permissions

| Feature constant | Actions | Nav group |
|---|---|---|
| `AppFeatures.Items` | View, Add, Edit, Delete | Catalog |
| `AppFeatures.Currencies` | View, Add, Edit, Delete | Catalog |

Pages/dialogs gated with `[Authorize(Policy = "Permission:Items.View")]` etc., action buttons wrapped in `<AuthorizeView Policy="...">`.
