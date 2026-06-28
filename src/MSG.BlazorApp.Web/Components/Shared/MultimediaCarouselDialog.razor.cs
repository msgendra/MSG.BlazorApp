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
