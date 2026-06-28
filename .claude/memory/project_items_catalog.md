---
name: project-items-catalog
description: Items catalog feature — Currency, Item, ItemMultimedia entities, CRUD pages, multimedia gallery with drag-to-reorder
metadata:
  type: project
---

# Items Catalog Feature

Full CRUD catalog with currencies, items, and per-item multimedia (images/video/documents). Items soft-delete; Currency and ItemMultimedia are hard-delete.

## Entities

| Entity | Base | Table | Notes |
|---|---|---|---|
| `Currency` | `AuditableEntity` | `Currencies` | Id, Name, ISO (unique, stored uppercase), IsEnabled |
| `Item` | `SoftDeletableEntity` | `Items` | Id, Name, Description, CurrencyId (Restrict), CategoryId (Restrict), Price |
| `ItemMultimedia` | `AuditableEntity` | `ItemMultimedia` | Id, ItemId (Cascade), Name, Description, FileUrl, MediaType (string), DisplayOrder, IsPrimary |

`MediaType` enum lives in `MSG.BlazorApp.Domain/Enums/MediaType.cs`: `Image, Video, Document, Audio`.

## CoverImageUrl — Derived at Query Time

`CoverImageUrl` is **not** stored on `Item`. It is projected in `ItemService.GetPagedAsync`:
```csharp
CoverImageUrl = x.Multimedia
    .OrderByDescending(m => m.IsPrimary)
    .ThenBy(m => m.DisplayOrder)
    .Select(m => (string?)m.FileUrl)
    .FirstOrDefault()
```

## EF Configuration (AppDbContext)

```csharp
builder.Entity<Currency>(e =>
{
    e.ToTable("Currencies");
    e.Property(c => c.ISO).HasMaxLength(3).IsRequired();
    e.HasIndex(c => c.ISO).IsUnique();
});

builder.Entity<Item>(e =>
{
    e.ToTable("Items");
    e.Property(i => i.Name).HasMaxLength(200).IsRequired();
    e.HasOne(i => i.Currency).WithMany().HasForeignKey(i => i.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    e.HasOne(i => i.Category).WithMany().HasForeignKey(i => i.CategoryId).OnDelete(DeleteBehavior.Restrict);
});

builder.Entity<ItemMultimedia>(e =>
{
    e.ToTable("ItemMultimedia");
    e.Property(m => m.MediaType).HasConversion<string>();
    e.HasOne(m => m.Item).WithMany(i => i.Multimedia).HasForeignKey(m => m.ItemId).OnDelete(DeleteBehavior.Cascade);
    e.HasQueryFilter(m => !m.Item.IsDeleted);  // mirrors Item's global soft-delete filter
});
```

**Important:** `ItemMultimedia` must have `HasQueryFilter(m => !m.Item.IsDeleted)` to match `Item`'s global soft-delete filter. Without it EF warns about the required-relationship/filter mismatch and queries on `ItemMultimedia` can return orphaned rows.

## Service Interfaces

| Interface | Location |
|---|---|
| `ICurrencyService` | `Application/Interfaces/ICurrencyService.cs` |
| `IItemService` | `Application/Interfaces/IItemService.cs` |
| `IItemMultimediaService` | `Application/Interfaces/IItemMultimediaService.cs` |

**`CurrencyService`**: ISO always stored as `.ToUpperInvariant()`. `DeleteAsync` blocks if any Item references the currency.

**`ItemMultimediaService.SaveFileAsync`**: saves to `{WebRootPath}/uploads/Items/{Guid:N}{ext}`, returns `/uploads/Items/{filename}`.

**`ItemMultimediaService.SetPrimaryAsync`**: clears `IsPrimary` on all siblings in one transaction before setting target.

## Unified Create/Edit Form Model

`UpdateItemRequest` is used for **both** create and edit — `Id = 0` means create. Validator uses:
```csharp
.MustAsync(async (request, name, ct) =>
    !await itemService.NameExistsAsync(name, request.Id > 0 ? request.Id : (int?)null, ct))
```

## Web Layer — Key Files

| File | Purpose |
|---|---|
| `Web/Components/Shared/MediaUploadItem.cs` | UI model (not a DTO): holds both existing and pending files for the gallery |
| `Web/Components/Pages/Admin/Items/ItemForm.razor[.cs]` | Combined create/edit page (`/catalog/items/new`, `/catalog/items/{Id:int}/edit`) |
| `Web/Components/Pages/Admin/Items/ItemList.razor[.cs]` | Server-side paged list, soft-delete, thumbnail |
| `Web/Components/Pages/Admin/Currencies/CurrencyList.razor[.cs]` | Server-side list with inline IsEnabled toggle |
| `Web/Components/Pages/Admin/Currencies/CurrencyCreate/EditDialog.razor[.cs]` | Create/edit dialogs |

## MediaUploadItem (Web-only UI model)

```csharp
public sealed class MediaUploadItem
{
    public int? ExistingId { get; set; }
    public string? ExistingFileUrl { get; set; }
    public IBrowserFile? PendingFile { get; set; }
    public string? PreviewSrc { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public MediaType MediaType { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsMarkedForDeletion { get; set; }
}
```

`ExistingId != null` = already saved to DB. `PendingFile != null` = new file waiting to be uploaded on save. `IsMarkedForDeletion` = staged for delete (applied on form submit).

## Permissions

`AppFeatures.Groups["Catalog"] = [ItemCategories, Items, Currencies]` — adding features to Groups automatically includes them in `AppFeatures.All`, which is what `SeedDataService` uses to seed permissions. No manual changes needed to the seeder.

## Resx Key Namespaces

`Items.*`, `ItemMultimedia.*`, `Currencies.*`, `Msg.Item*`, `Msg.Currency*`, `Permissions.Feature.Items`, `Permissions.Feature.Currencies`, `Common.SelectPlaceholder`, `Validation.SelectionRequired`

## EF LINQ Projection Gotcha

Cannot use C# collection expression `[]` inside an EF `.Select()` expression tree — it causes CS9175 at compile time. Use `new List<ItemMultimediaDto>()` instead:
```csharp
// Wrong — CS9175 in EF projection
Multimedia = []

// Correct
Multimedia = new List<ItemMultimediaDto>()
```
