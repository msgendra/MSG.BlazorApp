using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Georeferences.Countries;

public partial class CountryList
{
    [Inject] private ICountryService CountryService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<CountryDto> _table = default!;
    private string _searchString = string.Empty;

    private async Task<TableData<CountryDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedCountryRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "ISO2",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString
            };

            var result = await CountryService.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<CountryDto> { Items = [], TotalItems = 0 };

            return new TableData<CountryDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<CountryDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task OpenCreateDialog()
    {
        var dialog = await DialogService.ShowAsync<CountryCreateDialog>(L["Georeferences.CreateCountryTitle"]);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task OpenEditDialog(CountryDto country)
    {
        var parameters = new DialogParameters<CountryEditDialog>
        {
            { x => x.CountryId, country.Id }
        };
        var dialog = await DialogService.ShowAsync<CountryEditDialog>(L["Georeferences.EditCountryTitle"], parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task DeleteCountry(CountryDto country)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Georeferences.DeleteConfirmTitle"],
            string.Format(L["Georeferences.DeleteCountryConfirmMessage"], country.Name),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await CountryService.DeleteAsync(country.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CountryDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
