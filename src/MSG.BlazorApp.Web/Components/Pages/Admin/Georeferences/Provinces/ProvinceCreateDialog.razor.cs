using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Georeferences.Provinces;

public partial class ProvinceCreateDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Inject] private IProvinceService ProvinceService { get; set; } = default!;
    [Inject] private ICountryService CountryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly CreateProvinceRequest _model = new();
    private IReadOnlyList<CountryDto> _countries = [];
    private bool _loading;

    protected override async Task OnInitializedAsync()
    {
        var result = await CountryService.GetAllAsync();
        if (result.Success)
            _countries = result.Data ?? [];
    }

    private async Task HandleCreate()
    {
        _loading = true;
        try
        {
            var result = await ProvinceService.CreateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.ProvinceCreated"]);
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
