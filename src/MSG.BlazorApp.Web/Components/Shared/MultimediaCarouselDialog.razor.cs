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
    private Dictionary<string, object> _downloadAttrs = [];

    private IMultimediaItem? CurrentItem
    {
        get
        {
            if (_sortedItems.Count == 0) return null;
            var safeIndex = Math.Clamp(_selectedIndex, 0, _sortedItems.Count - 1);
            return _sortedItems[safeIndex];
        }
    }

    protected override void OnParametersSet()
    {
        (_sortedItems, _selectedIndex) = MultimediaCarouselHelpers.PrepareItems(Items, InitialIndex);
        _downloadAttrs = new Dictionary<string, object>
        {
            { "download", CurrentItem?.Name ?? string.Empty }
        };
    }

    private void Close() => MudDialog.Close();
}
