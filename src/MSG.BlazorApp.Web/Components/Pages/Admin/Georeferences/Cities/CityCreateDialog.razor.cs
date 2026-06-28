using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Georeferences.Cities;

public partial class CityCreateDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Inject] private ICityService CityService { get; set; } = default!;
    [Inject] private IProvinceService ProvinceService { get; set; } = default!;
    [Inject] private ICountryService CountryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly CreateCityRequest _model = new();
    private IReadOnlyList<CountryDto> _countries = [];
    private IReadOnlyList<ProvinceDto> _filteredProvinces = [];
    private int _selectedCountryId;
    private bool _loading;

    protected override async Task OnInitializedAsync()
    {
        var result = await CountryService.GetAllAsync();
        if (result.Success)
            _countries = result.Data ?? [];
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

    private async Task HandleCreate()
    {
        _loading = true;
        try
        {
            var result = await CityService.CreateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CityCreated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
