using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Components.Shared;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.ItemCategories;

public partial class ItemCategoryList
{
    [Inject] private IItemCategoryService ItemCategoryService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<ItemCategoryDto> _table = default!;
    private string _searchString = string.Empty;

    private async Task<TableData<ItemCategoryDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedItemCategoryRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "Name",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString
            };

            var result = await ItemCategoryService.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<ItemCategoryDto> { Items = [], TotalItems = 0 };

            return new TableData<ItemCategoryDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<ItemCategoryDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task OpenPreviewDialog(ItemCategoryDto category)
    {
        var parameters = new DialogParameters<MultimediaPreviewDialog>
        {
            { x => x.ImageUrl, category.ImageUrl! },
            { x => x.FileName, category.Name }
        };
        var options = new DialogOptions { MaxWidth = MaxWidth.Medium, FullWidth = true };
        await DialogService.ShowAsync<MultimediaPreviewDialog>(category.Name, parameters, options);
    }

    private async Task OpenCreateDialog()
    {
        var dialog = await DialogService.ShowAsync<ItemCategoryCreateDialog>(L["ItemCategories.CreateTitle"]);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task OpenEditDialog(ItemCategoryDto category)
    {
        var parameters = new DialogParameters<ItemCategoryEditDialog>
        {
            { x => x.CategoryId, category.Id }
        };
        var dialog = await DialogService.ShowAsync<ItemCategoryEditDialog>(L["ItemCategories.EditTitle"], parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task DeleteCategory(ItemCategoryDto category)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["ItemCategories.DeleteConfirmTitle"],
            string.Format(L["ItemCategories.DeleteConfirmMessage"], category.Name),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await ItemCategoryService.DeleteAsync(category.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CategoryDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
