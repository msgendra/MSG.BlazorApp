using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Items;

public partial class ItemList
{
    [Inject] private IItemService ItemService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<ItemDto> _table = default!;
    private string _searchString = string.Empty;

    private async Task<TableData<ItemDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedItemRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "Name",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString
            };

            var result = await ItemService.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<ItemDto> { Items = [], TotalItems = 0 };

            return new TableData<ItemDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<ItemDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task DeleteItem(ItemDto item)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Items.DeleteConfirmTitle"],
            string.Format(L["Items.DeleteConfirmMessage"], item.Name),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await ItemService.DeleteAsync(item.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.ItemDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
