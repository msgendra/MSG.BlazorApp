using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Georeferences.Cities;

public partial class CityEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Parameter] public int CityId { get; set; }

    [Inject] private ICityService CityService { get; set; } = default!;
    [Inject] private IProvinceService ProvinceService { get; set; } = default!;
    [Inject] private ICountryService CountryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly UpdateCityRequest _model = new();
    private IReadOnlyList<CountryDto> _countries = [];
    private IReadOnlyList<ProvinceDto> _filteredProvinces = [];
    private int _selectedCountryId;
    private bool _loading = true;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        var countriesTask = CountryService.GetAllAsync();
        var cityTask = CityService.GetByIdAsync(CityId);

        await Task.WhenAll(countriesTask, cityTask);

        if (countriesTask.Result.Success)
            _countries = countriesTask.Result.Data ?? [];

        var result = cityTask.Result;
        if (!result.Success || result.Data is null)
        {
            Notification.ShowError(L["Georeferences.LoadError"]);
            MudDialog.Cancel();
            return;
        }

        _model.Id = result.Data.Id;
        _model.Name = result.Data.Name;
        _model.ProvinceId = result.Data.ProvinceId;
        _model.Latitude = result.Data.Latitude;
        _model.Longitude = result.Data.Longitude;
        _model.PostalCodePattern = result.Data.PostalCodePattern;

        _selectedCountryId = result.Data.CountryId;

        if (_selectedCountryId > 0)
        {
            var provinceResult = await ProvinceService.GetAllAsync(_selectedCountryId);
            if (provinceResult.Success)
                _filteredProvinces = provinceResult.Data ?? [];
        }

        _loading = false;
    }

    private async Task OnCountryChanged()
    {
        _model.ProvinceId = 0;

        if (_selectedCountryId > 0)
        {
            var result = await ProvinceService.GetAllAsync(_selectedCountryId);
            _filteredProvinces = result.Success ? result.Data ?? [] : [];
        }
        else
        {
            _filteredProvinces = [];
        }

        StateHasChanged();
    }

    private async Task HandleEdit()
    {
        _saving = true;
        try
        {
            var result = await CityService.UpdateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CityUpdated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
