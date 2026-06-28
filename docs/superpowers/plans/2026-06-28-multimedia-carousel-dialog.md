# MultimediaCarouselDialog Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a reusable `MultimediaCarouselDialog` that displays a list of multimedia items (image, video, audio, document) in a MudBlazor carousel dialog, backed by a new `IMultimediaItem` interface.

**Architecture:** A new `IMultimediaItem` interface in `Contracts/Common/` abstracts the multimedia item shape. `ItemMultimediaDto` implements it. `MultimediaCarouselDialog` — a MudDialog wrapping `MudCarousel<object>` — accepts `IReadOnlyList<IMultimediaItem>` and renders each item with the correct native embed based on `MediaType`. No domain entity changes; no migrations.

**Tech Stack:** .NET 10, Blazor Server (InteractiveServer per-page render mode), MudBlazor 9.x, C# 13, FluentValidation (not used here), EF Core (not touched).

## Global Constraints

- Render mode: never add `@rendermode` to shared dialog components — only pages use it.
- MudBlazor 9.x API: `IMudDialogInstance` for dialog `[CascadingParameter]`; `ShowMessageBoxAsync` not `ShowMessageBox`.
- All user-facing strings use existing `.resx` keys — no new keys.
- Branch: `feature/multimedia-carousel-dialog` — never commit to `master` directly.
- After every task: `dotnet build MSG.BlazorApp.slnx` + `dotnet test MSG.BlazorApp.slnx` must pass.
- PowerShell terminal rules: no `&&`, `;`, `||` — use separate commands or tool-native flags.

---

## File Map

| Action | Path | Responsibility |
|--------|------|----------------|
| **Create** | `src/MSG.BlazorApp.Contracts/Common/IMultimediaItem.cs` | Shared interface consumed by the carousel component |
| **Modify** | `src/MSG.BlazorApp.Contracts/Items/ItemMultimediaDto.cs` | Add `: IMultimediaItem` |
| **Create** | `src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor` | Carousel markup |
| **Create** | `src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor.cs` | Parameters, sort, index, close logic |

---

## Task 1: IMultimediaItem interface + ItemMultimediaDto wiring

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/Common/IMultimediaItem.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Items/ItemMultimediaDto.cs`

**Interfaces:**
- Produces: `IMultimediaItem` — consumed by Task 2's component parameter

- [ ] **Step 1: Create the feature branch**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" checkout -b feature/multimedia-carousel-dialog
```

Expected: `Switched to a new branch 'feature/multimedia-carousel-dialog'`

- [ ] **Step 2: Create `IMultimediaItem`**

Create `src/MSG.BlazorApp.Contracts/Common/IMultimediaItem.cs`:

```csharp
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Common;

public interface IMultimediaItem
{
    string Name { get; }
    string FileUrl { get; }
    MediaType MediaType { get; }
    int DisplayOrder { get; }
    bool IsPrimary { get; }
}
```

- [ ] **Step 3: Update `ItemMultimediaDto` to implement `IMultimediaItem`**

The current file at `src/MSG.BlazorApp.Contracts/Items/ItemMultimediaDto.cs` becomes:

```csharp
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Items;

public class ItemMultimediaDto : IMultimediaItem
{
    public int Id { get; init; }
    public int ItemId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string FileUrl { get; init; } = string.Empty;
    public MediaType MediaType { get; init; }
    public int DisplayOrder { get; init; }
    public bool IsPrimary { get; init; }
}
```

All five interface members (`Name`, `FileUrl`, `MediaType`, `DisplayOrder`, `IsPrimary`) already existed as `init` properties — `{ get; init; }` satisfies `{ get; }` interface members.

- [ ] **Step 4: Build**

```powershell
dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"
```

Expected: `Build succeeded` with 0 errors.

- [ ] **Step 5: Run tests**

```powershell
dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"
```

Expected: all tests pass.

- [ ] **Step 6: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add "src/MSG.BlazorApp.Contracts/Common/IMultimediaItem.cs" "src/MSG.BlazorApp.Contracts/Items/ItemMultimediaDto.cs"
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat: add IMultimediaItem interface and wire ItemMultimediaDto"
```

---

## Task 2: MultimediaCarouselDialog component

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor.cs`

**Interfaces:**
- Consumes: `IMultimediaItem` from Task 1 (`MSG.BlazorApp.Contracts.Common`)
- Consumes: `MediaType` enum (`MSG.BlazorApp.Domain.Enums`) — `Image`, `Video`, `Audio`, `Document`
- Consumes: `IMudDialogInstance` (MudBlazor) — `[CascadingParameter]`
- Consumes: `IStringLocalizer<SharedResource>` — existing keys `Common.Download`, `Common.Close`
- Produces: `MultimediaCarouselDialog` — opened by callers via `IDialogService.ShowAsync<MultimediaCarouselDialog>`

- [ ] **Step 1: Create the code-behind**

Create `src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor.cs`:

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Localization;
using MudBlazor;

namespace MSG.BlazorApp.Web.Components.Shared;

public partial class MultimediaCarouselDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public IReadOnlyList<IMultimediaItem> Items { get; set; } = [];
    [Parameter] public int InitialIndex { get; set; }

    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private IReadOnlyList<IMultimediaItem> _sortedItems = [];
    private int _selectedIndex;

    private IMultimediaItem? CurrentItem =>
        _sortedItems.Count > 0 ? _sortedItems[_selectedIndex] : null;

    private Dictionary<string, object> DownloadAttrs => new()
    {
        { "download", CurrentItem?.Name ?? string.Empty }
    };

    protected override void OnParametersSet()
    {
        _sortedItems = Items.OrderBy(x => x.DisplayOrder).ToList().AsReadOnly();
        _selectedIndex = Math.Clamp(InitialIndex, 0, Math.Max(0, _sortedItems.Count - 1));
    }

    private void Close() => MudDialog.Close();
}
```

- [ ] **Step 2: Create the Razor template**

Create `src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor`:

```razor
@using MSG.BlazorApp.Domain.Enums

<MudDialog>
    <DialogContent>
        <MudCarousel Class="mud-width-full"
                     Style="height:70vh;"
                     ShowArrows="true"
                     ShowBullets="true"
                     EnableSwipeGesture="true"
                     AutoCycle="false"
                     @bind-SelectedIndex="_selectedIndex"
                     TData="object">
            @foreach (var item in _sortedItems)
            {
                <MudCarouselItem Transition="Transition.Slide">
                    <div class="d-flex flex-column align-center justify-center"
                         style="height:100%;position:relative;">
                        @if (item.MediaType == MediaType.Image)
                        {
                            <img src="@item.FileUrl"
                                 alt="@item.Name"
                                 style="max-width:100%;max-height:65vh;object-fit:contain;" />
                        }
                        else if (item.MediaType == MediaType.Video)
                        {
                            <video src="@item.FileUrl" controls
                                   style="max-width:100%;max-height:65vh;">
                            </video>
                        }
                        else if (item.MediaType == MediaType.Audio)
                        {
                            <MudText Typo="Typo.subtitle2" Class="mb-2">@item.Name</MudText>
                            <audio src="@item.FileUrl" controls></audio>
                        }
                        else
                        {
                            <iframe src="@item.FileUrl"
                                    title="@item.Name"
                                    style="width:100%;height:65vh;border:none;">
                            </iframe>
                        }
                        <div style="position:absolute;bottom:8px;left:0;right:0;
                                    text-align:center;background:rgba(0,0,0,0.4);padding:4px;">
                            <MudText Typo="Typo.caption" Style="color:white;">@item.Name</MudText>
                        </div>
                    </div>
                </MudCarouselItem>
            }
        </MudCarousel>
    </DialogContent>
    <DialogActions>
        <div class="d-flex justify-space-between" style="width:100%;">
            @if (CurrentItem is not null)
            {
                <MudButton StartIcon="@Icons.Material.Filled.Download"
                           Color="Color.Primary"
                           Variant="Variant.Text"
                           Href="@CurrentItem.FileUrl"
                           Target="_blank"
                           UserAttributes="@DownloadAttrs">
                    @L["Common.Download"]
                </MudButton>
            }
            else
            {
                <span></span>
            }
            <MudButton OnClick="Close" Variant="Variant.Filled">
                @L["Common.Close"]
            </MudButton>
        </div>
    </DialogActions>
</MudDialog>
```

- [ ] **Step 3: Build**

```powershell
dotnet build "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"
```

Expected: `Build succeeded` with 0 errors.

- [ ] **Step 4: Run tests**

```powershell
dotnet test "G:\Development\Personal\Projects\MSG.BlazorApp\MSG.BlazorApp.slnx"
```

Expected: all tests pass.

- [ ] **Step 5: Commit**

```powershell
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" add "src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor" "src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor.cs"
git -C "G:\Development\Personal\Projects\MSG.BlazorApp" commit -m "feat: add MultimediaCarouselDialog with MudCarousel"
```
