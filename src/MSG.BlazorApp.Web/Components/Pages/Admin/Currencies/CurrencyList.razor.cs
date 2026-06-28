using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Currencies;

public partial class CurrencyList
{
    [Inject] private ICurrencyService CurrencyService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<CurrencyDto> _table = default!;
    private string _searchString = string.Empty;

    private async Task<TableData<CurrencyDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedCurrencyRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "ISO",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString
            };

            var result = await CurrencyService.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<CurrencyDto> { Items = [], TotalItems = 0 };

            return new TableData<CurrencyDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<CurrencyDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task OpenCreateDialog()
    {
        var dialog = await DialogService.ShowAsync<CurrencyCreateDialog>(L["Currencies.CreateTitle"]);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task OpenEditDialog(CurrencyDto currency)
    {
        var parameters = new DialogParameters<CurrencyEditDialog>
        {
            { x => x.CurrencyId, currency.Id }
        };
        var dialog = await DialogService.ShowAsync<CurrencyEditDialog>(L["Currencies.EditTitle"], parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task ToggleEnabled(CurrencyDto currency, bool newValue)
    {
        var request = new UpdateCurrencyRequest
        {
            Id = currency.Id,
            Name = currency.Name,
            ISO = currency.ISO,
            IsEnabled = newValue
        };
        var result = await CurrencyService.UpdateAsync(request);
        if (result.Success)
            await _table.ReloadServerData();
        else
            Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
    }

    private async Task DeleteCurrency(CurrencyDto currency)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Currencies.DeleteConfirmTitle"],
            string.Format(L["Currencies.DeleteConfirmMessage"], currency.Name),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await CurrencyService.DeleteAsync(currency.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CurrencyDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
