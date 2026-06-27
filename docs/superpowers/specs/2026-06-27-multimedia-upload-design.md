# MultimediaUpload — Design Spec
**Date:** 2026-06-27
**Branch:** feature/soft-delete (extend in place)
**Status:** Approved

---

## Overview

Replace the plain `ImageUrl` `MudTextField` in `ItemCategoryCreateDialog` and `ItemCategoryEditDialog` with a new reusable shared component: `MultimediaUpload`. The component handles file selection (button or drag-and-drop), builds base64 previews, and raises `IBrowserFile` callbacks to the parent. It is designed to be used anywhere in the app where file picking + preview is needed.

---

## Files

| Action | Path |
|---|---|
| Create | `src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor` |
| Create | `src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor.cs` |
| Modify | `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor` |
| Modify | `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor.cs` |
| Modify | `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor` |
| Modify | `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor.cs` |
| Modify | `src/MSG.BlazorApp.Application/Validators/CreateItemCategoryRequestValidator.cs` |
| Modify | `src/MSG.BlazorApp.Application/Validators/UpdateItemCategoryRequestValidator.cs` |
| Modify | `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` |
| Modify | `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx` |

---

## Component: `MultimediaUpload`

### UploadMode enum

Defined in `MultimediaUpload.razor.cs` (UI-only concept):

```csharp
public enum UploadMode { Button, DropZone }
```

### Parameters

```csharp
// Behaviour
[Parameter] public bool Multiple { get; set; }                        // default false = single file
[Parameter] public UploadMode Mode { get; set; } = UploadMode.Button;
[Parameter] public string Accept { get; set; } = ".jpg,.jpeg,.png,.webp,.gif";
[Parameter] public long MaxFileSize { get; set; } = 5L * 1024 * 1024; // 5 MB

// Pre-fill for Edit scenarios
[Parameter] public string? ExistingUrl { get; set; }

// Callbacks — parent decides what to do with the file(s)
[Parameter] public EventCallback<IBrowserFile> FileSelected { get; set; }                  // single mode
[Parameter] public EventCallback<IReadOnlyList<IBrowserFile>> FilesSelected { get; set; }  // multiple mode
[Parameter] public EventCallback FileCleared { get; set; }                                 // all selection removed
```

### Internal state

```csharp
private List<(IBrowserFile File, string PreviewSrc)> _previews = [];
private bool _dragging;         // DropZone mode: true while files are dragged over
private bool _existingCleared;  // true after user explicitly removes the ExistingUrl preview
```

### Core methods

```csharp
private async Task OnFilesChanged(IReadOnlyList<IBrowserFile> files)
{
    if (Multiple)
    {
        foreach (var f in files)
            _previews.Add((f, await BuildPreview(f)));
        await FilesSelected.InvokeAsync(_previews.Select(p => p.File).ToList());
    }
    else
    {
        var file = files.FirstOrDefault();
        if (file is null) return;
        _previews = [(file, await BuildPreview(file))];
        await FileSelected.InvokeAsync(file);
    }
}

private async Task<string> BuildPreview(IBrowserFile file)
{
    using var stream = file.OpenReadStream(maxAllowedSize: MaxFileSize);
    using var ms = new MemoryStream();
    await stream.CopyToAsync(ms);
    return $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
}

private async Task RemoveFile(IBrowserFile file)
{
    _previews.RemoveAll(p => p.File == file);
    if (_previews.Count == 0)
        await FileCleared.InvokeAsync();
}

private async Task ClearExisting()
{
    _existingCleared = true;
    await FileCleared.InvokeAsync();
}
```

`MudFileUpload` is always typed as `T="IReadOnlyList<IBrowserFile>"` internally — this avoids duplicating markup. The `Multiple` flag controls which callback fires.

### Preview visibility rule

| Condition | What is shown |
|---|---|
| `ExistingUrl != null && !_existingCleared && _previews.Count == 0` | ExistingUrl image with remove button |
| `_previews.Count > 0` | Selected-file previews (MudGrid) |
| Neither | Nothing below the trigger |

### Markup — Button mode

```razor
<MudFileUpload T="IReadOnlyList<IBrowserFile>"
               Accept="@Accept"
               MaxFileSize="@MaxFileSize"
               FilesChanged="OnFilesChanged">
    <CustomContent>
        <MudButton Variant="Variant.Outlined"
                   Color="Color.Primary"
                   StartIcon="@Icons.Material.Filled.Upload"
                   OnClick="@context.OpenFilePickerAsync">
            @(Multiple ? L["MultimediaUpload.AddFiles"] : L["MultimediaUpload.SelectFile"])
        </MudButton>
    </CustomContent>
    <SelectedTemplate />
</MudFileUpload>
```

### Markup — DropZone mode

```razor
<MudFileUpload T="IReadOnlyList<IBrowserFile>"
               @ondragenter="() => _dragging = true"
               @ondragleave="() => _dragging = false"
               @ondrop="() => _dragging = false"
               Accept="@Accept"
               MaxFileSize="@MaxFileSize"
               FilesChanged="OnFilesChanged">
    <CustomContent>
        <MudPaper Outlined="true"
                  Class="@($"pa-6 d-flex flex-column align-center gap-2 cursor-pointer{(_dragging ? " mud-border-primary" : "")}")"
                  @onclick="context.OpenFilePickerAsync">
            <MudIcon Icon="@Icons.Material.Filled.CloudUpload"
                     Size="Size.Large"
                     Color="Color.Primary" />
            <MudText Typo="Typo.body2">@L["MultimediaUpload.DragDropHint"]</MudText>
        </MudPaper>
    </CustomContent>
    <SelectedTemplate />
</MudFileUpload>
```

### Markup — Preview grid (shared by both modes)

```razor
<MudGrid Class="mt-2">
    @if (!string.IsNullOrEmpty(ExistingUrl) && !_existingCleared && _previews.Count == 0)
    {
        <MudItem xs="12" sm="6" md="4">
            <MudPaper Elevation="2" Class="pa-1 position-relative">
                <img src="@ExistingUrl"
                     style="width:100%;height:120px;object-fit:cover;border-radius:4px;" />
                <MudIconButton Icon="@Icons.Material.Filled.Close"
                               Size="Size.Small" Color="Color.Error"
                               Style="position:absolute;top:2px;right:2px;"
                               OnClick="ClearExisting" />
            </MudPaper>
        </MudItem>
    }
    @foreach (var (file, src) in _previews)
    {
        var f = file;
        <MudItem xs="12" sm="6" md="4">
            <MudPaper Elevation="2" Class="pa-1 position-relative">
                <img src="@src"
                     style="width:100%;height:120px;object-fit:cover;border-radius:4px;" />
                <MudText Typo="Typo.caption" Class="text-truncate px-1">@file.Name</MudText>
                <MudIconButton Icon="@Icons.Material.Filled.Close"
                               Size="Size.Small" Color="Color.Error"
                               Style="position:absolute;top:2px;right:2px;"
                               OnClick="() => RemoveFile(f)" />
            </MudPaper>
        </MudItem>
    }
</MudGrid>
```

---

## Dialog Integration

### ItemCategoryCreateDialog

**Razor** — replace the `ImageUrl` `MudTextField` `MudItem` with:

```razor
<MudItem xs="12">
    <MultimediaUpload FileSelected="OnFileSelected"
                      FileCleared="OnFileCleared"
                      Mode="UploadMode.Button" />
</MudItem>
```

**Code-behind** — add adapter methods:

```csharp
private async Task OnFileSelected(IBrowserFile file)
{
    using var stream = file.OpenReadStream(maxAllowedSize: 5L * 1024 * 1024);
    using var ms = new MemoryStream();
    await stream.CopyToAsync(ms);
    _model.ImageUrl = $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
}

private void OnFileCleared() => _model.ImageUrl = null;
```

### ItemCategoryEditDialog

**Razor** — replace the `ImageUrl` `MudTextField` `MudItem` with:

```razor
<MudItem xs="12">
    <MultimediaUpload FileSelected="OnFileSelected"
                      FileCleared="OnFileCleared"
                      ExistingUrl="@_model.ImageUrl"
                      Mode="UploadMode.Button" />
</MudItem>
```

**Code-behind** — same adapter methods as Create dialog (added alongside existing logic).

---

## Validator Update

The existing `ImageUrl` validator rejects `data:` URIs (it requires a valid absolute http/https URI). Update both `CreateItemCategoryRequestValidator` and `UpdateItemCategoryRequestValidator` to accept either:

- A valid absolute `http`/`https` URI, **or**
- A string starting with `data:image/` (base64 preview from file picker)

New rule:

```csharp
RuleFor(x => x.ImageUrl)
    .Must(url => string.IsNullOrEmpty(url)
        || url.StartsWith("data:image/")
        || (Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
    .When(x => !string.IsNullOrEmpty(x.ImageUrl))
    .WithMessage(x => localizer["Validation.InvalidUrl"]);
```

---

## Localization Keys

Add to both `SharedResource.resx` (ES default) and `SharedResource.en-US.resx`:

| Key | ES | EN |
|---|---|---|
| `MultimediaUpload.SelectFile` | Seleccionar archivo | Select File |
| `MultimediaUpload.AddFiles` | Agregar archivos | Add Files |
| `MultimediaUpload.DragDropHint` | Arrastra archivos aquí o haz clic para examinar | Drag files here or click to browse |
| `MultimediaUpload.Remove` | Eliminar | Remove |

---

## Out of Scope

- Server-side file storage (blob/CDN) — the base64 data URI is a temporary placeholder stored in `ImageUrl`. A dedicated upload service and storage layer will be added when that feature is prioritised.
- File type validation in the component — `Accept` restricts the OS picker but does not validate the actual MIME type server-side. Server-side validation is deferred with the upload service.
- Progress indicators for large uploads — 5 MB limit keeps this negligible in practice.
- Image resizing / compression before preview — out of scope for now.
