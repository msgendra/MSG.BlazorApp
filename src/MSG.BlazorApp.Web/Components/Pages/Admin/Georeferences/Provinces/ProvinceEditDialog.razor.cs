using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Georeferences.Provinces;

public partial class ProvinceEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Parameter] public int ProvinceId { get; set; }

    [Inject] private IProvinceService ProvinceService { get; set; } = default!;
    [Inject] private ICountryService CountryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly UpdateProvinceRequest _model = new();
    private IReadOnlyList<CountryDto> _countries = [];
    private bool _loading = true;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        var countriesTask = CountryService.GetAllAsync();
        var provinceTask = ProvinceService.GetByIdAsync(ProvinceId);

        await Task.WhenAll(countriesTask, provinceTask);

        if (countriesTask.Result.Success)
            _countries = countriesTask.Result.Data ?? [];

        var result = provinceTask.Result;
        if (!result.Success || result.Data is null)
        {
            Notification.ShowError(L["Georeferences.LoadError"]);
            MudDialog.Cancel();
            return;
        }

        _model.Id = result.Data.Id;
        _model.Name = result.Data.Name;
        _model.CountryId = result.Data.CountryId;
        _loading = false;
    }

    private async Task HandleEdit()
    {
        _saving = true;
        try
        {
            var result = await ProvinceService.UpdateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.ProvinceUpdated"]);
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
