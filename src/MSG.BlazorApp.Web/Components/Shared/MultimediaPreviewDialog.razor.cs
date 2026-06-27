using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Shared;

public partial class MultimediaPreviewDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Parameter] public string ImageUrl { get; set; } = string.Empty;
    [Parameter] public string? FileName { get; set; }

    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private Dictionary<string, object> _downloadAttrs = [];

    protected override void OnParametersSet()
    {
        _downloadAttrs = new Dictionary<string, object>
        {
            { "download", FileName ?? string.Empty }
        };
    }

    private void Close() => MudDialog.Close();
}
