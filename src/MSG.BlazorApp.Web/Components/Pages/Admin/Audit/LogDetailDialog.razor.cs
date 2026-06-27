using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Contracts.Audit;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Audit;

public partial class LogDetailDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public LogEntryDto Entry { get; set; } = null!;

    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private void Close() => MudDialog.Cancel();

    private static Color GetLevelColor(string level) => level switch
    {
        "ERR" or "FTL" => Color.Error,
        "WRN" => Color.Warning,
        "INF" => Color.Info,
        _ => Color.Default
    };
}
