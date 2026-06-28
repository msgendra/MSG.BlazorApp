using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Currencies;

public partial class CurrencyEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Parameter] public int CurrencyId { get; set; }

    [Inject] private ICurrencyService CurrencyService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly UpdateCurrencyRequest _model = new();
    private bool _loading = true;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        var result = await CurrencyService.GetByIdAsync(CurrencyId);
        if (!result.Success || result.Data is null)
        {
            Notification.ShowError(L["Currencies.LoadError"]);
            MudDialog.Cancel();
            return;
        }

        _model.Id = result.Data.Id;
        _model.Name = result.Data.Name;
        _model.ISO = result.Data.ISO;
        _model.IsEnabled = result.Data.IsEnabled;
        _loading = false;
    }

    private async Task HandleEdit()
    {
        _saving = true;
        try
        {
            var result = await CurrencyService.UpdateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CurrencyUpdated"]);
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
