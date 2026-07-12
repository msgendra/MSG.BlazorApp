using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Parameters;

public partial class TestEmailDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Inject] private IEmailJobService EmailJobService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly SendTestEmailRequest _model = new();
    private bool _sending;

    private void HandleSend()
    {
        _sending = true;
        try
        {
            EmailJobService.EnqueueGenericEmail(
                _model.To,
                L["Parameters.TestEmailSubject"],
                L["Parameters.TestEmailTitle"],
                L["Parameters.TestEmailBody"],
                CultureInfo.CurrentUICulture.Name);

            Notification.ShowSuccess(L["Msg.TestEmailQueued"]);
            MudDialog.Close(DialogResult.Ok(true));
        }
        catch (Exception)
        {
            Notification.ShowError(L["Msg.TestEmailQueueFailed"]);
        }
        finally
        {
            _sending = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
