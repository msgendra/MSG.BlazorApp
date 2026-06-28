using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Georeferences.Countries;

public partial class CountryEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Parameter] public int CountryId { get; set; }

    [Inject] private ICountryService CountryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly UpdateCountryRequest _model = new();
    private bool _loading = true;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        var result = await CountryService.GetByIdAsync(CountryId);
        if (!result.Success || result.Data is null)
        {
            Notification.ShowError(L["Georeferences.LoadError"]);
            MudDialog.Cancel();
            return;
        }

        _model.Id = result.Data.Id;
        _model.Name = result.Data.Name;
        _model.ISO2 = result.Data.ISO2;
        _model.ISO3 = result.Data.ISO3;
        _model.ISONumeric = result.Data.ISONumeric;
        _model.PhonePrefix = result.Data.PhonePrefix;
        _model.IsEnabled = result.Data.IsEnabled;
        _loading = false;
    }

    private async Task HandleEdit()
    {
        _saving = true;
        try
        {
            var result = await CountryService.UpdateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CountryUpdated"]);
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
