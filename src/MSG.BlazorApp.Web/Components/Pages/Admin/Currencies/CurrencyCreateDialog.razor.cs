using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Currencies;

public partial class CurrencyCreateDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Inject] private ICurrencyService CurrencyService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly CreateCurrencyRequest _model = new();
    private bool _loading;

    private async Task HandleCreate()
    {
        _loading = true;
        try
        {
            var result = await CurrencyService.CreateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CurrencyCreated"]);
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
