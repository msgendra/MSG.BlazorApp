using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Georeferences.Cities;

public partial class CityList
{
    [Inject] private ICityService CityService { get; set; } = default!;
    [Inject] private IProvinceService ProvinceService { get; set; } = default!;
    [Inject] private ICountryService CountryService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<CityDto> _table = default!;
    private string _searchString = string.Empty;
    private int _selectedCountryId;
    private int _selectedProvinceId;
    private IReadOnlyList<CountryDto> _countries = [];
    private IReadOnlyList<ProvinceDto> _allProvinces = [];
    private IReadOnlyList<ProvinceDto> _filteredProvinces = [];

    protected override async Task OnInitializedAsync()
    {
        var result = await CountryService.GetAllAsync();
        if (result.Success)
            _countries = result.Data ?? [];

        var provinceResult = await ProvinceService.GetAllAsync();
        if (provinceResult.Success)
            _allProvinces = provinceResult.Data ?? [];
    }

    private async Task OnCountryChanged()
    {
        _selectedProvinceId = 0;

        if (_selectedCountryId > 0)
        {
            var result = await ProvinceService.GetAllAsync(_selectedCountryId);
            _filteredProvinces = result.Success ? result.Data ?? [] : [];
        }
        else
        {
            _filteredProvinces = _allProvinces;
        }

        await _table.ReloadServerData();
    }

    private async Task<TableData<CityDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedCityRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "Name",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString,
                ProvinceId = _selectedProvinceId > 0 ? _selectedProvinceId : null,
                CountryId = _selectedCountryId > 0 ? _selectedCountryId : null
            };

            var result = await CityService.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<CityDto> { Items = [], TotalItems = 0 };

            return new TableData<CityDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<CityDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task OpenCreateDialog()
    {
        var dialog = await DialogService.ShowAsync<CityCreateDialog>(L["Georeferences.CreateCityTitle"]);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task OpenEditDialog(CityDto city)
    {
        var parameters = new DialogParameters<CityEditDialog>
        {
            { x => x.CityId, city.Id }
        };
        var dialog = await DialogService.ShowAsync<CityEditDialog>(L["Georeferences.EditCityTitle"], parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task DeleteCity(CityDto city)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Georeferences.DeleteConfirmTitle"],
            string.Format(L["Georeferences.DeleteCityConfirmMessage"], city.Name),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await CityService.DeleteAsync(city.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CityDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
