using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Shared;

public partial class AvatarUpload
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;

    [Parameter] public string? AvatarUrl { get; set; }
    [Parameter] public string? UserInitials { get; set; }
    [Parameter] public EventCallback<AvatarFileData> FileSelected { get; set; }

    private const long MaxFileSize = 2L * 1024 * 1024;
    private string? _previewSrc;

    private async Task OnFileSelected(IBrowserFile file)
    {
        if (file.Size > MaxFileSize)
        {
            var maxSizeMb = MaxFileSize / (1024.0 * 1024);
            Notification.ShowError(L["MultimediaUpload.FileTooLarge", maxSizeMb]);
            return;
        }

        try
        {
            using var stream = file.OpenReadStream(maxAllowedSize: MaxFileSize);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            _previewSrc = $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
            var data = new AvatarFileData(ms.ToArray(), file.Name, file.ContentType);
            await FileSelected.InvokeAsync(data);
        }
        catch
        {
            _previewSrc = null;
        }
    }
}

public sealed record AvatarFileData(byte[] Data, string FileName, string ContentType);
