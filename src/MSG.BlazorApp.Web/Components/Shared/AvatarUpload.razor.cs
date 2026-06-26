using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Shared;

public partial class AvatarUpload
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    [Parameter] public string? AvatarUrl { get; set; }
    [Parameter] public string? UserInitials { get; set; }
    [Parameter] public EventCallback<IBrowserFile> FileSelected { get; set; }

    private string? _previewSrc;

    private async Task OnFileSelected(IBrowserFile file)
    {
        const long maxPreviewBytes = 2L * 1024 * 1024;
        try
        {
            using var stream = file.OpenReadStream(maxAllowedSize: maxPreviewBytes);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            _previewSrc = $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
        }
        catch
        {
            _previewSrc = null;
        }
        await FileSelected.InvokeAsync(file);
    }
}
