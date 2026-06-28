# MultimediaCarouselDialog — Design Spec

**Date:** 2026-06-28  
**Status:** Approved

## Overview

A reusable MudBlazor dialog component that displays a list of multimedia items (images, videos, audio, documents) in a MudCarousel. Replaces the single-image `MultimediaPreviewDialog` for multi-item scenarios while leaving that component in place for single-image quick-previews.

## Contracts Layer

### New interface: `IMultimediaItem`

**File:** `src/MSG.BlazorApp.Contracts/Common/IMultimediaItem.cs`

```csharp
public interface IMultimediaItem
{
    string Name { get; }
    string FileUrl { get; }
    MediaType MediaType { get; }
    int DisplayOrder { get; }
    bool IsPrimary { get; }
}
```

### Updated DTO: `ItemMultimediaDto`

`ItemMultimediaDto` gains `: IMultimediaItem`. No property changes — all five interface members already exist on the DTO.

## Component

### Files

- `src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor`
- `src/MSG.BlazorApp.Web/Components/Shared/MultimediaCarouselDialog.razor.cs`

### Parameters

| Parameter | Type | Default | Description |
|---|---|---|---|
| `Items` | `IReadOnlyList<IMultimediaItem>` | required | Items to display, sorted by `DisplayOrder` |
| `InitialIndex` | `int` | `0` | Slide to show on open |

### Carousel layout

`MudDialog` wrapping `MudCarousel<object>` with `@bind-SelectedIndex="_selectedIndex"`, `ShowArrows="true"`, `ShowBullets="true"`, `EnableSwipeGesture="true"`, `AutoCycle="false"`.

Items are sorted by `DisplayOrder` ascending inside the component's `OnParametersSet` — callers do not need to pre-sort.

Each `<MudCarouselItem>` renders the correct native embed based on `MediaType`:

| MediaType | Render |
|---|---|
| Image | `<img>` — `max-height: 70vh; object-fit: contain` |
| Video | `<video controls>` — `max-width: 100%` |
| Audio | centered `<audio controls>` with file name above |
| Document | `<iframe>` — `width: 100%; height: 70vh` |

Each slide shows the item name in a `MudText Typo.caption` overlay at the bottom.

### Code-behind

```csharp
[CascadingParameter] IMudDialogInstance MudDialog
[Parameter] IReadOnlyList<IMultimediaItem> Items
[Parameter] int InitialIndex  // default 0
[Inject] IStringLocalizer<SharedResource> L

private int _selectedIndex;

// OnParametersSet: _selectedIndex = InitialIndex
// CurrentItem => Items.Count > 0 ? Items[_selectedIndex] : null
// Close() => MudDialog.Close()
```

### Dialog actions

- **Download/Open button** — `Href="@CurrentItem?.FileUrl"` with `download` attribute for the current item name; updates as `_selectedIndex` changes.
- **Close button** — calls `Close()`.

### Localization

No new keys required. Uses:
- `Common.Preview` — dialog title
- `Common.Download` — download button
- `Common.Close` — close button

## Usage Pattern

```csharp
private async Task OpenCarousel(int clickedIndex)
{
    var parameters = new DialogParameters
    {
        { nameof(MultimediaCarouselDialog.Items), _multimedia.Cast<IMultimediaItem>().ToList() },
        { nameof(MultimediaCarouselDialog.InitialIndex), clickedIndex }
    };
    await DialogService.ShowAsync<MultimediaCarouselDialog>(
        L["Common.Preview"], parameters,
        new DialogOptions { MaxWidth = MaxWidth.Large, FullWidth = true });
}
```

## What Is Not Changing

- `MultimediaPreviewDialog` stays for single-image quick-preview.
- No EF Core migrations — pure UI + Contracts change.
- No new localization keys.
- `ItemMultimedia` domain entity is not modified.
