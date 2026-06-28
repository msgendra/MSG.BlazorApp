using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Georeferences.Provinces;

public partial class ProvinceList
{
    [Inject] private IProvinceService ProvinceService { get; set; } = default!;
    [Inject] private ICountryService CountryService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<ProvinceDto> _table = default!;
    private string _searchString = string.Empty;
    private int _selectedCountryId;
    private IReadOnlyList<CountryDto> _countries = [];

    protected override async Task OnInitializedAsync()
    {
        var result = await CountryService.GetAllAsync();
        if (result.Success)
            _countries = result.Data ?? [];
    }

    private async Task<TableData<ProvinceDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedProvinceRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "Name",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString,
                CountryId = _selectedCountryId > 0 ? _selectedCountryId : null
            };

            var result = await ProvinceService.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<ProvinceDto> { Items = [], TotalItems = 0 };

            return new TableData<ProvinceDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<ProvinceDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task OpenCreateDialog()
    {
        var dialog = await DialogService.ShowAsync<ProvinceCreateDialog>(L["Georeferences.CreateProvinceTitle"]);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task OpenEditDialog(ProvinceDto province)
    {
        var parameters = new DialogParameters<ProvinceEditDialog>
        {
            { x => x.ProvinceId, province.Id }
        };
        var dialog = await DialogService.ShowAsync<ProvinceEditDialog>(L["Georeferences.EditProvinceTitle"], parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task DeleteProvince(ProvinceDto province)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Georeferences.DeleteConfirmTitle"],
            string.Format(L["Georeferences.DeleteProvinceConfirmMessage"], province.Name),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await ProvinceService.DeleteAsync(province.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.ProvinceDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
