# MultimediaUpload Component Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the plain `ImageUrl` text field in `ItemCategoryCreateDialog` and `ItemCategoryEditDialog` with a new reusable `MultimediaUpload` shared component that supports file picking (button or drag-and-drop), base64 preview, and removal.

**Architecture:** A pure view component raises `IBrowserFile` callbacks to parent dialogs. Dialogs convert the file to a base64 data URL and store it in `_model.ImageUrl`. Validators are updated to accept `data:image/` URIs alongside `http`/`https` URLs. The component always uses `MudFileUpload T="IReadOnlyList<IBrowserFile>"` internally — the `Multiple` flag controls which callback fires and whether previously selected files are accumulated.

**Tech Stack:** MudBlazor 9.x (`MudFileUpload`), Blazor Server, FluentValidation, `IStringLocalizer<SharedResource>`

## Global Constraints

- No `@rendermode` on shared or dialog components — they inherit from the hosting page
- Code-behind pattern: `.razor` = markup only (no `@inject`, no `@code`); `.razor.cs` = `partial class` with `[Inject]`
- All `@using` directives are in `src/MSG.BlazorApp.Web/Components/_Imports.razor` — do NOT add `@using` to individual `.razor` files unless for a namespace NOT already listed there. `_Imports.razor` already imports: `MudBlazor`, `Microsoft.AspNetCore.Components.Forms`, `MSG.BlazorApp.Web.Components.Shared`, `Microsoft.Extensions.Localization`, `MSG.BlazorApp.Contracts.Localization`, `MSG.BlazorApp.Web.Services`, `MSG.BlazorApp.Application.Interfaces`
- `UploadMode` enum is defined in `MultimediaUpload.razor.cs` in namespace `MSG.BlazorApp.Web.Components.Shared`
- Default `MaxFileSize`: `5L * 1024 * 1024` (5 MB) — used identically in the component and dialog adapters
- Localization: inject `IStringLocalizer<SharedResource>` as field named `L`; all user-facing strings go through `L["Key"]`
- Validator tests use `FluentValidation.TestHelper` and mock `IStringLocalizer<SharedResource>` with Moq
- Build command: `dotnet build G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx`
- Test command: `dotnet test G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx`
- Git commands use: `git -C "G:\Development\Personal\Projects\MSG.BlazorApp" <args>`

---

### Task 1: Localization keys

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Produces: keys `MultimediaUpload.SelectFile`, `MultimediaUpload.AddFiles`, `MultimediaUpload.DragDropHint`, `MultimediaUpload.Remove` — referenced verbatim by Task 3

- [ ] **Step 1: Add keys to SharedResource.resx (ES — default language)**

Open `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`. Locate the `<!-- Msg -->` or `<!-- Validation -->` comment block near the end. Add the following block immediately before the closing `</root>` tag:

```xml
  <!-- MultimediaUpload -->
  <data name="MultimediaUpload.SelectFile" xml:space="preserve"><value>Seleccionar archivo</value></data>
  <data name="MultimediaUpload.AddFiles" xml:space="preserve"><value>Agregar archivos</value></data>
  <data name="MultimediaUpload.DragDropHint" xml:space="preserve"><value>Arrastra archivos aquí o haz clic para examinar</value></data>
  <data name="MultimediaUpload.Remove" xml:space="preserve"><value>Eliminar</value></data>
```

- [ ] **Step 2: Add keys to SharedResource.en-US.resx (EN)**

Open `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`. Add the following block immediately before the closing `</root>` tag:

```xml
  <!-- MultimediaUpload -->
  <data name="MultimediaUpload.SelectFile" xml:space="preserve"><value>Select File</value></data>
  <data name="MultimediaUpload.AddFiles" xml:space="preserve"><value>Add Files</value></data>
  <data name="MultimediaUpload.DragDropHint" xml:space="preserve"><value>Drag files here or click to browse</value></data>
  <data name="MultimediaUpload.Remove" xml:space="preserve"><value>Remove</value></data>
```

- [ ] **Step 3: Build the Contracts project to verify XML is valid**

Run: `dotnet build G:\Development\Personal\Projects\MSG.BlazorApp\src\MSG.BlazorApp.Contracts\MSG.BlazorApp.Contracts.csproj`

Expected: `Build succeeded. 0 Error(s).`

- [ ] **Step 4: Commit**

```
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(localization): add MultimediaUpload resx keys"
```

---

### Task 2: Validator update + tests

**Files:**
- Modify: `src/MSG.BlazorApp.Application/Validators/CreateItemCategoryRequestValidator.cs`
- Modify: `src/MSG.BlazorApp.Application/Validators/UpdateItemCategoryRequestValidator.cs`
- Create: `tests/MSG.BlazorApp.Tests/Validators/ItemCategoryRequestValidatorTests.cs`

**Interfaces:**
- Consumes: `CreateItemCategoryRequest.ImageUrl` (string?), `UpdateItemCategoryRequest.ImageUrl` (string?)
- Produces: both validators accept `null`, `""`, any `https://` URL, and any `data:image/` URI for `ImageUrl`; reject `ftp://`, `file://`, plain strings like `"not-a-url"`

**Context — current validator code (for reference):**

Both validators currently have this `ImageUrl` rule:
```csharp
RuleFor(x => x.ImageUrl)
    .Must(url => Uri.TryCreate(url, UriKind.Absolute, out _))
    .When(x => !string.IsNullOrEmpty(x.ImageUrl))
    .WithMessage(_ => localizer["Validation.InvalidUrl"]);
```
This rejects `data:image/png;base64,...` strings. The fix adds a `data:image/` check before the URI parse.

- [ ] **Step 1: Write failing tests**

Create `tests/MSG.BlazorApp.Tests/Validators/ItemCategoryRequestValidatorTests.cs`:

```csharp
using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class ItemCategoryRequestValidatorTests
{
    private readonly CreateItemCategoryRequestValidator _create;
    private readonly UpdateItemCategoryRequestValidator _update;

    public ItemCategoryRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));
        _create = new CreateItemCategoryRequestValidator(localizer.Object);
        _update = new UpdateItemCategoryRequestValidator(localizer.Object);
    }

    // --- CreateItemCategoryRequest ---

    [Fact]
    public void Create_Should_Pass_When_ImageUrl_IsNull()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = null };
        _create.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Pass_When_ImageUrl_IsEmpty()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "" };
        _create.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Pass_When_ImageUrl_IsHttps()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "https://example.com/img.png" };
        _create.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Pass_When_ImageUrl_IsDataUri()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "data:image/png;base64,abc123" };
        _create.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Fail_When_ImageUrl_IsPlainString()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "not-a-url" };
        _create.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Fail_When_ImageUrl_HasUnsupportedScheme()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "ftp://example.com/img.png" };
        _create.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Fail_When_Name_IsEmpty()
    {
        var req = new CreateItemCategoryRequest { Name = "" };
        _create.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Name);
    }

    // --- UpdateItemCategoryRequest ---

    [Fact]
    public void Update_Should_Pass_When_ImageUrl_IsDataUri()
    {
        var req = new UpdateItemCategoryRequest { Id = 1, Name = "X", ImageUrl = "data:image/jpeg;base64,xyz" };
        _update.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Update_Should_Fail_When_ImageUrl_HasUnsupportedScheme()
    {
        var req = new UpdateItemCategoryRequest { Id = 1, Name = "X", ImageUrl = "ftp://bad-scheme.com" };
        _update.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ImageUrl);
    }
}
```

- [ ] **Step 2: Run tests to confirm the two data-URI tests fail**

Run: `dotnet test G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx --filter "FullyQualifiedName~ItemCategoryRequestValidatorTests"`

Expected: `Create_Should_Pass_When_ImageUrl_IsDataUri` and `Update_Should_Pass_When_ImageUrl_IsDataUri` fail. The other 5 tests may pass already.

- [ ] **Step 3: Update CreateItemCategoryRequestValidator**

Replace the full content of `src/MSG.BlazorApp.Application/Validators/CreateItemCategoryRequestValidator.cs`:

```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class CreateItemCategoryRequestValidator : AbstractValidator<CreateItemCategoryRequest>
{
    public CreateItemCategoryRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(1000)
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.ImageUrl)
            .Must(url => url!.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)
                || (Uri.TryCreate(url, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
            .When(x => !string.IsNullOrEmpty(x.ImageUrl))
            .WithMessage(_ => localizer["Validation.InvalidUrl"]);
    }
}
```

- [ ] **Step 4: Update UpdateItemCategoryRequestValidator**

Replace the full content of `src/MSG.BlazorApp.Application/Validators/UpdateItemCategoryRequestValidator.cs`:

```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateItemCategoryRequestValidator : AbstractValidator<UpdateItemCategoryRequest>
{
    public UpdateItemCategoryRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.Id)
            .GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(1000)
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.ImageUrl)
            .Must(url => url!.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)
                || (Uri.TryCreate(url, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
            .When(x => !string.IsNullOrEmpty(x.ImageUrl))
            .WithMessage(_ => localizer["Validation.InvalidUrl"]);
    }
}
```

- [ ] **Step 5: Run all tests**

Run: `dotnet test G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx`

Expected: All tests pass. The two previously failing data-URI tests now pass.

- [ ] **Step 6: Commit**

```
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Application/Validators/CreateItemCategoryRequestValidator.cs src/MSG.BlazorApp.Application/Validators/UpdateItemCategoryRequestValidator.cs tests/MSG.BlazorApp.Tests/Validators/ItemCategoryRequestValidatorTests.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(validators): accept data:image/ URIs in ImageUrl rule, add tests"
```

---

### Task 3: MultimediaUpload component

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor.cs`

**Interfaces:**
- Consumes: localization keys from Task 1 (keys `MultimediaUpload.SelectFile`, `MultimediaUpload.AddFiles`, `MultimediaUpload.DragDropHint`, `MultimediaUpload.Remove`)
- Produces:
  - `UploadMode` enum (`Button` | `DropZone`) in namespace `MSG.BlazorApp.Web.Components.Shared`
  - `MultimediaUpload` component with parameters listed in Global Constraints; consumed by Task 4

**No automated tests** — this is a Blazor UI component. Verification is a successful build.

- [ ] **Step 1: Create MultimediaUpload.razor.cs**

Create `src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor.cs` with this exact content:

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Shared;

public enum UploadMode { Button, DropZone }

public partial class MultimediaUpload
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    [Parameter] public bool Multiple { get; set; }
    [Parameter] public UploadMode Mode { get; set; } = UploadMode.Button;
    [Parameter] public string Accept { get; set; } = ".jpg,.jpeg,.png,.webp,.gif";
    [Parameter] public long MaxFileSize { get; set; } = 5L * 1024 * 1024;
    [Parameter] public string? ExistingUrl { get; set; }
    [Parameter] public EventCallback<IBrowserFile> FileSelected { get; set; }
    [Parameter] public EventCallback<IReadOnlyList<IBrowserFile>> FilesSelected { get; set; }
    [Parameter] public EventCallback FileCleared { get; set; }

    private List<(IBrowserFile File, string PreviewSrc)> _previews = [];
    private bool _dragging;
    private bool _existingCleared;

    private bool ShowExistingUrl =>
        !string.IsNullOrEmpty(ExistingUrl) && !_existingCleared && _previews.Count == 0;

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
}
```

- [ ] **Step 2: Create MultimediaUpload.razor**

Create `src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor` with this exact content.

Do NOT add any `@using` directives — all required namespaces are already in `_Imports.razor`:

```razor
<div class="multimedia-upload">
    @if (Mode == UploadMode.Button)
    {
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
    }
    else
    {
        <MudFileUpload T="IReadOnlyList<IBrowserFile>"
                       @ondragenter="@(() => _dragging = true)"
                       @ondragleave="@(() => _dragging = false)"
                       @ondrop="@(() => _dragging = false)"
                       Accept="@Accept"
                       MaxFileSize="@MaxFileSize"
                       FilesChanged="OnFilesChanged">
            <CustomContent>
                <MudPaper Outlined="true"
                          Class="@($"pa-6 d-flex flex-column align-center gap-2 cursor-pointer{(_dragging ? " mud-border-primary" : "")}")"
                          @onclick="@(async () => await context.OpenFilePickerAsync())">
                    <MudIcon Icon="@Icons.Material.Filled.CloudUpload"
                             Size="Size.Large"
                             Color="Color.Primary" />
                    <MudText Typo="Typo.body2">@L["MultimediaUpload.DragDropHint"]</MudText>
                </MudPaper>
            </CustomContent>
            <SelectedTemplate />
        </MudFileUpload>
    }

    @if (ShowExistingUrl || _previews.Count > 0)
    {
        <MudGrid Class="mt-2">
            @if (ShowExistingUrl)
            {
                <MudItem xs="12" sm="6" md="4">
                    <MudPaper Elevation="2" Class="pa-1 position-relative">
                        <img src="@ExistingUrl"
                             style="width:100%;height:120px;object-fit:cover;border-radius:4px;"
                             alt="" />
                        <MudIconButton Icon="@Icons.Material.Filled.Close"
                                       Size="Size.Small"
                                       Color="Color.Error"
                                       aria-label="@L["MultimediaUpload.Remove"]"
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
                             style="width:100%;height:120px;object-fit:cover;border-radius:4px;"
                             alt="@file.Name" />
                        <MudText Typo="Typo.caption" Class="text-truncate px-1">@file.Name</MudText>
                        <MudIconButton Icon="@Icons.Material.Filled.Close"
                                       Size="Size.Small"
                                       Color="Color.Error"
                                       aria-label="@L["MultimediaUpload.Remove"]"
                                       Style="position:absolute;top:2px;right:2px;"
                                       OnClick="@(() => RemoveFile(f))" />
                    </MudPaper>
                </MudItem>
            }
        </MudGrid>
    }
</div>
```

- [ ] **Step 3: Build the solution**

Run: `dotnet build G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx`

Expected: `Build succeeded. 0 Error(s).`

- [ ] **Step 4: Commit**

```
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor src/MSG.BlazorApp.Web/Components/Shared/MultimediaUpload.razor.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(shared): add MultimediaUpload reusable Blazor component"
```

---

### Task 4: Dialog integration

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor.cs`

**Interfaces:**
- Consumes: `MultimediaUpload` component and `UploadMode` enum from Task 3
- Consumes: `IBrowserFile` (already in scope via `_Imports.razor`)
- The `UploadMode` enum is in `MSG.BlazorApp.Web.Components.Shared` which is already imported globally

**No new test file** — the service-layer tests are unaffected; build verification is sufficient.

- [ ] **Step 1: Replace ItemCategoryCreateDialog.razor**

Replace the full content of `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor`:

```razor
@using MSG.BlazorApp.Contracts.ItemCategories

<MudDialog>
    <TitleContent>@L["ItemCategories.CreateTitle"]</TitleContent>
    <DialogContent>
        <EditForm Model="_model" OnValidSubmit="HandleCreate">
            <FluentValidationValidator />
            <MudGrid>
                <MudItem xs="12">
                    <MudTextField @bind-Value="_model.Name"
                                  Label="@L["ItemCategories.Name"]"
                                  Variant="Variant.Outlined"
                                  For="@(() => _model.Name)" />
                </MudItem>
                <MudItem xs="12">
                    <MudTextField @bind-Value="_model.Description"
                                  Label="@L["ItemCategories.Description"]"
                                  Variant="Variant.Outlined"
                                  Lines="3"
                                  For="@(() => _model.Description)" />
                </MudItem>
                <MudItem xs="12">
                    <MultimediaUpload FileSelected="OnFileSelected"
                                      FileCleared="OnFileCleared"
                                      Mode="UploadMode.Button" />
                </MudItem>
            </MudGrid>
            <MudButton ButtonType="ButtonType.Submit"
                       Variant="Variant.Filled"
                       Color="Color.Primary"
                       Class="mt-3"
                       Disabled="_loading">
                @(_loading ? L["Common.Creating"] : L["ItemCategories.CreateTitle"])
            </MudButton>
        </EditForm>
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">@L["Common.Cancel"]</MudButton>
    </DialogActions>
</MudDialog>
```

- [ ] **Step 2: Replace ItemCategoryCreateDialog.razor.cs**

Replace the full content of `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor.cs`:

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.ItemCategories;

public partial class ItemCategoryCreateDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Inject] private IItemCategoryService ItemCategoryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly CreateItemCategoryRequest _model = new();
    private bool _loading;

    private async Task OnFileSelected(IBrowserFile file)
    {
        using var stream = file.OpenReadStream(maxAllowedSize: 5L * 1024 * 1024);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        _model.ImageUrl = $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
    }

    private void OnFileCleared() => _model.ImageUrl = null;

    private async Task HandleCreate()
    {
        _loading = true;
        try
        {
            var result = await ItemCategoryService.CreateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CategoryCreated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
```

- [ ] **Step 3: Replace ItemCategoryEditDialog.razor**

Replace the full content of `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor`:

```razor
@using MSG.BlazorApp.Contracts.ItemCategories

<MudDialog>
    <TitleContent>@L["ItemCategories.EditTitle"]</TitleContent>
    <DialogContent>
        @if (_loading)
        {
            <MudProgressCircular Indeterminate="true" />
        }
        else if (_loadError)
        {
            <MudAlert Severity="Severity.Error">@L["ItemCategories.LoadError"]</MudAlert>
        }
        else
        {
            <EditForm Model="_model" OnValidSubmit="HandleUpdate">
                <FluentValidationValidator />
                <MudGrid>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_model.Name"
                                      Label="@L["ItemCategories.Name"]"
                                      Variant="Variant.Outlined"
                                      For="@(() => _model.Name)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_model.Description"
                                      Label="@L["ItemCategories.Description"]"
                                      Variant="Variant.Outlined"
                                      Lines="3"
                                      For="@(() => _model.Description)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MultimediaUpload FileSelected="OnFileSelected"
                                          FileCleared="OnFileCleared"
                                          ExistingUrl="@_model.ImageUrl"
                                          Mode="UploadMode.Button" />
                    </MudItem>
                </MudGrid>
                <MudButton ButtonType="ButtonType.Submit"
                           Variant="Variant.Filled"
                           Color="Color.Primary"
                           Class="mt-3"
                           Disabled="_saving">
                    @(_saving ? L["Common.Saving"] : L["Common.SaveChanges"])
                </MudButton>
            </EditForm>
        }
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">@L["Common.Cancel"]</MudButton>
    </DialogActions>
</MudDialog>
```

- [ ] **Step 4: Replace ItemCategoryEditDialog.razor.cs**

Replace the full content of `src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor.cs`:

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.ItemCategories;

public partial class ItemCategoryEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public int CategoryId { get; set; }

    [Inject] private IItemCategoryService ItemCategoryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly UpdateItemCategoryRequest _model = new();
    private bool _loading = true;
    private bool _loadError;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var result = await ItemCategoryService.GetByIdAsync(CategoryId);
            if (result.Success && result.Data is not null)
            {
                _model.Id = result.Data.Id;
                _model.Name = result.Data.Name;
                _model.Description = result.Data.Description;
                _model.ImageUrl = result.Data.ImageUrl;
            }
            else
            {
                _loadError = true;
            }
        }
        catch
        {
            _loadError = true;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task OnFileSelected(IBrowserFile file)
    {
        using var stream = file.OpenReadStream(maxAllowedSize: 5L * 1024 * 1024);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        _model.ImageUrl = $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
    }

    private void OnFileCleared() => _model.ImageUrl = null;

    private async Task HandleUpdate()
    {
        _saving = true;
        try
        {
            var result = await ItemCategoryService.UpdateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CategoryUpdated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
```

- [ ] **Step 5: Build**

Run: `dotnet build G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx`

Expected: `Build succeeded. 0 Error(s).`

- [ ] **Step 6: Run all tests**

Run: `dotnet test G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx`

Expected: All tests pass (count will include the new validator tests from Task 2).

- [ ] **Step 7: Commit**

```
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryCreateDialog.razor.cs src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor src/MSG.BlazorApp.Web/Components/Pages/Admin/ItemCategories/ItemCategoryEditDialog.razor.cs
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat(item-categories): replace ImageUrl text field with MultimediaUpload component"
```
