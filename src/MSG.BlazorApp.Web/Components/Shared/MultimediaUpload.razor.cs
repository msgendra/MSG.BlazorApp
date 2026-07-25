using System.IO;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Domain.Enums;
using MSG.BlazorApp.Web.Services;
using MudBlazor;

namespace MSG.BlazorApp.Web.Components.Shared;

public enum UploadMode { Button, DropZone }

public partial class MultimediaUpload
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;

    [Parameter] public bool Multiple { get; set; }
    [Parameter] public UploadMode Mode { get; set; } = UploadMode.Button;
    [Parameter] public string Accept { get; set; } = ".jpg,.jpeg,.png,.webp,.gif";
    [Parameter] public long MaxFileSize { get; set; } = 20L * 1024 * 1024;
    [Parameter] public string? ExistingUrl { get; set; }
    [Parameter] public EventCallback<IBrowserFile> FileSelected { get; set; }
    [Parameter] public EventCallback<IReadOnlyList<IBrowserFile>> FilesSelected { get; set; }
    [Parameter] public EventCallback FileCleared { get; set; }

    // Gallery / reorder mode
    [Parameter] public bool EnableReorder { get; set; }
    [Parameter] public List<MediaUploadItem> MediaItems { get; set; } = [];
    [Parameter] public EventCallback<List<MediaUploadItem>> MediaItemsChanged { get; set; }

    private List<(IBrowserFile File, string PreviewSrc)> _previews = [];
    private bool _dragging;
    private bool _existingCleared;
    // MudDropContainer doesn't pick up property mutations on its bound Items (e.g. a
    // deleted/favorited item) until its own internal snapshot is refreshed -- explicit
    // Refresh() after every external mutation keeps it in sync (it self-refreshes only
    // on its own drag-and-drop completion).
    private MudDropContainer<MediaUploadItem>? _dropContainer;

    private bool ShowExistingUrl =>
        !string.IsNullOrEmpty(ExistingUrl) && !_existingCleared && _previews.Count == 0;

    private async Task OnFilesChanged(IReadOnlyList<IBrowserFile> files)
    {
        var maxSizeMb = MaxFileSize / (1024.0 * 1024);
        foreach (var f in files)
        {
            if (f.Size > MaxFileSize)
            {
                Notification.ShowError(L["MultimediaUpload.FileTooLarge", maxSizeMb]);
                return;
            }
        }

        try
        {
            if (EnableReorder)
            {
                foreach (var f in files)
                {
                    var (preview, stream) = await BuildPreviewWithStream(f);
                    var item = new MediaUploadItem
                    {
                        PendingFile = f,
                        PendingFileStream = stream,
                        PreviewSrc = preview,
                        Name = Path.GetFileNameWithoutExtension(f.Name),
                        MediaType = DetectMediaType(f.ContentType),
                        DisplayOrder = MediaItems.Count,
                        IsPrimary = MediaItems.Count == 0
                    };
                    MediaItems.Add(item);
                }
                await MediaItemsChanged.InvokeAsync(MediaItems);
                RefreshDropContainer();
                return;
            }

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
                var previewSrc = await BuildPreview(file);
                _previews = [(file, previewSrc)];
                await FileSelected.InvokeAsync(file);
            }
        }
        catch (IOException)
        {
            Notification.ShowError(L["MultimediaUpload.FileTooLarge", maxSizeMb]);
        }
        catch (InvalidOperationException)
        {
            Notification.ShowError(L["MultimediaUpload.FileTooLarge", maxSizeMb]);
        }
    }

    private async Task<string> BuildPreview(IBrowserFile file)
    {
        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return string.Empty;
        using var stream = file.OpenReadStream(maxAllowedSize: MaxFileSize);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        return $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
    }

    private async Task<(string PreviewSrc, MemoryStream Stream)> BuildPreviewWithStream(IBrowserFile file)
    {
        using var stream = file.OpenReadStream(maxAllowedSize: MaxFileSize);
        var ms = new MemoryStream();
        await stream.CopyToAsync(ms);

        var preview = string.Empty;
        if (file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            ms.Position = 0;
            preview = $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
        }

        ms.Position = 0;
        return (preview, ms);
    }

    private async Task OnDropZoneChange(InputFileChangeEventArgs e)
    {
        _dragging = false;
        var files = e.GetMultipleFiles(maximumFileCount: EnableReorder || Multiple ? 100 : 1);
        await OnFilesChanged(files);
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

    private async Task MarkForDeletion(MediaUploadItem item)
    {
        item.IsMarkedForDeletion = true;
        RenumberDisplayOrder();
        await MediaItemsChanged.InvokeAsync(MediaItems);
        RefreshDropContainer();
    }

    private async Task RemovePending(MediaUploadItem item)
    {
        MediaItems.Remove(item);
        RenumberDisplayOrder();
        await MediaItemsChanged.InvokeAsync(MediaItems);
        RefreshDropContainer();
    }

    private async Task SetPrimary(MediaUploadItem item)
    {
        foreach (var m in MediaItems)
            m.IsPrimary = false;
        item.IsPrimary = true;
        await MediaItemsChanged.InvokeAsync(MediaItems);
        RefreshDropContainer();
    }

    // MudDropZone.GetItems() re-reads the Items *parameter* on every render, but that
    // parameter only gets a fresh value when this component re-evaluates its own
    // "Items=..." Razor expression. Refresh() only tells the zone to re-render with
    // whatever Items it currently holds -- calling it before this component's own
    // StateHasChanged() races the zone's refresh against a still-stale Items value
    // (e.g. one that still includes a just-deleted item). Forcing this component's
    // re-render first guarantees the zone refreshes against the current filtered list.
    private void RefreshDropContainer()
    {
        StateHasChanged();
        _dropContainer?.Refresh();
    }

    private async Task OnItemDropped(MudItemDropInfo<MediaUploadItem> dropInfo)
    {
        if (dropInfo.Item is null) return;
        var visible = MediaItems.Where(m => !m.IsMarkedForDeletion).OrderBy(m => m.DisplayOrder).ToList();
        var oldIndex = visible.IndexOf(dropInfo.Item);
        if (oldIndex < 0) return;
        visible.RemoveAt(oldIndex);
        var newIndex = Math.Clamp(dropInfo.IndexInZone, 0, visible.Count);
        visible.Insert(newIndex, dropInfo.Item);
        for (var i = 0; i < visible.Count; i++)
            visible[i].DisplayOrder = i;
        await MediaItemsChanged.InvokeAsync(MediaItems);
        RefreshDropContainer();
    }

    private void RenumberDisplayOrder()
    {
        var order = 0;
        foreach (var item in MediaItems.Where(m => !m.IsMarkedForDeletion).OrderBy(m => m.DisplayOrder))
            item.DisplayOrder = order++;
    }

    private static MediaType DetectMediaType(string contentType) => contentType switch
    {
        var t when t.StartsWith("image/", StringComparison.OrdinalIgnoreCase) => MediaType.Image,
        var t when t.StartsWith("video/", StringComparison.OrdinalIgnoreCase) => MediaType.Video,
        var t when t.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) => MediaType.Audio,
        _ => MediaType.Document
    };

    private static string MediaTypeIcon(MediaType type) => type switch
    {
        MediaType.Video => Icons.Material.Filled.VideoFile,
        MediaType.Audio => Icons.Material.Filled.AudioFile,
        MediaType.Document => Icons.Material.Filled.Description,
        _ => Icons.Material.Filled.Image
    };
}
