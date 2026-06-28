# ItemCategories Feature

Admin CRUD for `ItemCategory` entities with soft delete, server-side image storage, and name uniqueness validation.

## Key Files

| File | Purpose |
|---|---|
| `src/MSG.BlazorApp.Domain/Entities/ItemCategory.cs` | Entity extending `SoftDeletableEntity` |
| `src/MSG.BlazorApp.Domain/Entities/SoftDeletableEntity.cs` | Abstract base: `IsDeleted`, `DeletedAt`, `DeletedBy` |
| `src/MSG.BlazorApp.Domain/Interfaces/ISoftDeletableEntity.cs` | Marker interface for soft-delete entities |
| `src/MSG.BlazorApp.Application/Interfaces/IItemCategoryService.cs` | `GetPagedAsync`, `GetByIdAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`, `SaveImageAsync`, `NameExistsAsync` |
| `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs` | Implementation; takes `IWebHostEnvironment` for file writes |
| `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs` | `DbSet<ItemCategory>`, global query filter `!e.IsDeleted`, SoftDelete intercept in `SaveChangesAsync` |
| `src/MSG.BlazorApp.Application/Validators/CreateItemCategoryRequestValidator.cs` | FluentValidation with async `NameExistsAsync` uniqueness check |
| `src/MSG.BlazorApp.Application/Validators/UpdateItemCategoryRequestValidator.cs` | Same, excludes self via `excludeId = request.Id` |
| `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/` | List, Create dialog, Edit dialog |
| `src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor[.cs]` | Shared file upload component (Button + DropZone modes) |

## Soft Delete Infrastructure

`ISoftDeletableEntity` / `SoftDeletableEntity`:
```csharp
public abstract class SoftDeletableEntity : AuditableEntity, ISoftDeletableEntity
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}
```

**Global query filter** in `AppDbContext.OnModelCreating`:
```csharp
foreach (var entityType in modelBuilder.Model.GetEntityTypes())
{
    if (typeof(ISoftDeletableEntity).IsAssignableFrom(entityType.ClrType))
        modelBuilder.Entity(entityType.ClrType).HasQueryFilter(
            e => !EF.Property<bool>(e, nameof(ISoftDeletableEntity.IsDeleted)));
}
```

**EF intercept** in `AppDbContext.SaveChangesAsync` — before calling base, for any `ISoftDeletableEntity` entry with state `Deleted`:
```csharp
entry.State = EntityState.Modified;
entity.IsDeleted = true;
entity.DeletedAt = DateTime.UtcNow;
entity.DeletedBy = _currentUser.UserId;
```
This converts hard deletes to soft deletes transparently.

**`AuditAction.SoftDelete`** is emitted by the audit trail for these; mapped to display `"Delete"` in the UI — see `project_audit_log.md`.

## Image File Storage

`SaveImageAsync` in `ItemCategoryService`:
- Writes to `{IWebHostEnvironment.WebRootPath}/uploads/ItemCategories/{Guid:N}{ext}`
- Returns the server-relative URL `/uploads/ItemCategories/{filename}`
- `DeleteAsync` calls `TryDeleteImageFile` which only deletes files whose URL starts with `/uploads/ItemCategories/` (never touches external URLs)

**Consuming page pattern** (defer save until form submit):
```csharp
private IBrowserFile? _pendingFile;

private void OnFileSelected(IBrowserFile file) => _pendingFile = file;
private void OnFileCleared() { _pendingFile = null; _model.ImageUrl = null; }

private async Task HandleCreate()
{
    if (_pendingFile != null)
    {
        await using var stream = _pendingFile.OpenReadStream(maxAllowedSize: 5 * 1024 * 1024);
        var saveResult = await CategoryService.SaveImageAsync(stream, _pendingFile.Name, ct);
        if (!saveResult.Success) { /* show error */ return; }
        _model.ImageUrl = saveResult.Data;
    }
    // then call CreateAsync / UpdateAsync
}
```

## Name Uniqueness Validation

`NameExistsAsync(string name, int? excludeId = null, CancellationToken ct)` — case-insensitive `.ToLower()` comparison in EF query.

**FluentValidation rule pattern** (two separate `RuleFor` chains — critical):
```csharp
// Chain 1: sync rules
RuleFor(x => x.Name)
    .NotEmpty()
    .MaximumLength(200);

// Chain 2: async uniqueness (separate chain because .When() at end applies to ALL rules in same chain)
RuleFor(x => x.Name)
    .MustAsync(async (name, ct) => !await categoryService.NameExistsAsync(name, ct: ct))
    .WithMessage(_ => localizer["Validation.CategoryNameAlreadyExists"])
    .When(x => !string.IsNullOrWhiteSpace(x.Name));
```

For Update, use the three-arg `MustAsync` overload to pass `excludeId`:
```csharp
.MustAsync(async (request, name, ct) => !await categoryService.NameExistsAsync(name, request.Id, ct))
```

**Tests:** All tests must be `async Task` and use `TestValidateAsync` — sync `TestValidate` throws `AsyncValidatorInvokedSynchronouslyException` when the validator has `MustAsync` rules.

## MultimediaUpload Shared Component

`src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor[.cs]`

### Parameters

| Parameter | Type | Default | Purpose |
|---|---|---|---|
| `Multiple` | `bool` | `false` | Allow multiple files |
| `Mode` | `UploadMode` | `Button` | `Button` or `DropZone` |
| `Accept` | `string` | `.jpg,.jpeg,.png,.webp,.gif` | File type filter |
| `MaxFileSize` | `long` | 5 MB | Max bytes for preview stream |
| `ExistingUrl` | `string?` | — | Shows current saved image |
| `FileSelected` | `EventCallback<IBrowserFile>` | — | Single-file mode callback |
| `FilesSelected` | `EventCallback<IReadOnlyList<IBrowserFile>>` | — | Multi-file mode callback |
| `FileCleared` | `EventCallback` | — | Called when preview removed |
| `EnableReorder` | `bool` | `false` | Shows drag-to-reorder gallery using `MudDropContainer<MediaUploadItem>` |
| `MediaItems` | `List<MediaUploadItem>` | — | Two-way bindable gallery model (use `@bind-MediaItems`) |
| `MediaItemsChanged` | `EventCallback<List<MediaUploadItem>>` | — | Fired on gallery change |

### EnableReorder Gallery Mode

When `EnableReorder="true"`, the component renders a `MudDropContainer<MediaUploadItem>` gallery instead of the button/dropzone. The consuming page passes `@bind-MediaItems="_mediaItems"` where `_mediaItems` is a `List<MediaUploadItem>`.

Gallery actions available per item: set primary (star icon), mark for deletion (trash icon), and drag-to-reorder. `OnItemDropped` reorders by `IndexInZone` then calls `RenumberDisplayOrder`.

The consuming page is responsible for: uploading pending files, calling `IItemMultimediaService`, and deleting marked items — the component only manages the list state.

### DropZone Implementation (Important)

**Do NOT use `MudFileUpload` with `DragAndDrop="true"`** — MudBlazor's `.mud-file-upload-dragover` CSS sets `height:100%` but the parent `.mud-file-upload` element has no explicit height, so the overlay collapses to 0 and drops fall through to the browser (opening the file in a new window).

**Correct pattern** — transparent `<InputFile>` absolutely positioned over a `MudPaper`:
```razor
<div style="position: relative;">
    <MudPaper Outlined="true"
              Class="@($"pa-6 d-flex flex-column align-center gap-2{(_dragging ? " mud-border-primary" : "")}")">
        <MudIcon Icon="@Icons.Material.Filled.CloudUpload" Size="Size.Large" Color="Color.Primary" />
        <MudText Typo="Typo.body2">@L["MultimediaUpload.DragDropHint"]</MudText>
    </MudPaper>
    <InputFile OnChange="OnDropZoneChange"
               accept="@Accept"
               multiple="@Multiple"
               style="position:absolute;inset:0;width:100%;height:100%;opacity:0;cursor:pointer;"
               @ondragenter="@(() => _dragging = true)"
               @ondragleave="@(() => _dragging = false)"
               @ondragend="@(() => _dragging = false)" />
</div>
```

Browser natively handles drops on `<input type="file">` without any `preventDefault` JS.

### Preview X Button

Preview thumbnails use `position:relative; overflow:hidden` on the `MudPaper` wrapper so the close `MudIconButton` (positioned absolute top-right) stays clipped inside the card and doesn't float over dialogs:
```razor
<MudPaper Elevation="2" Class="pa-1" Style="position:relative; overflow:hidden;">
    <img ... />
    <MudIconButton Style="position:absolute;top:2px;right:2px;" ... />
</MudPaper>
```

### Resx Keys

`MultimediaUpload.SelectFile`, `MultimediaUpload.AddFiles`, `MultimediaUpload.DragDropHint`, `MultimediaUpload.Remove`
