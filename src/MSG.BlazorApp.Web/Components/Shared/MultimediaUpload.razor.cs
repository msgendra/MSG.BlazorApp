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
            var previewSrc = await BuildPreview(file);
            _previews = [(file, previewSrc)];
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

    private async Task OnDropZoneChange(InputFileChangeEventArgs e)
    {
        _dragging = false;
        var files = e.GetMultipleFiles(maximumFileCount: Multiple ? 100 : 1);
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
}
