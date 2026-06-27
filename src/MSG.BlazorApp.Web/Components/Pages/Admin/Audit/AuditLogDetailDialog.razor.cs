using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Contracts.Audit;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Audit;

public partial class AuditLogDetailDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public AuditLogDto Entry { get; set; } = null!;

    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private record DiffRow(string Property, string? OldValue, string? NewValue);

    private List<DiffRow> _diffRows = [];

    protected override void OnParametersSet()
    {
        _diffRows = BuildDiffRows();
    }

    private List<DiffRow> BuildDiffRows()
    {
        var old = Entry.GetParsedOldValues();
        var newVals = Entry.GetParsedNewValues();

        var allKeys = new SortedSet<string>();
        if (old is not null) allKeys.UnionWith(old.Keys);
        if (newVals is not null) allKeys.UnionWith(newVals.Keys);

        var rows = allKeys.Select(key => new DiffRow(
            Property: key,
            OldValue: old is not null && old.TryGetValue(key, out var ov) ? FormatValue(ov) : null,
            NewValue: newVals is not null && newVals.TryGetValue(key, out var nv) ? FormatValue(nv) : null
        ));

        if (Entry.Action == "Update")
            rows = rows.Where(r => r.OldValue != r.NewValue);

        return rows.ToList();
    }

    private static string? FormatValue(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Null => null,
        JsonValueKind.Undefined => null,
        _ => element.ToString()
    };

    private void Close() => MudDialog.Cancel();

    private static Color GetActionColor(string action) => action switch
    {
        "Insert" => Color.Success,
        "Delete" => Color.Error,
        "Update" => Color.Warning,
        _ => Color.Default
    };
}
