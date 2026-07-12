// src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Parameters;

public partial class Parameters
{
    [Inject] private IParameterService ParameterService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;

    private readonly EmailSettingsDto _model = new();
    private bool _loaded;
    private bool _loadError;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        var result = await ParameterService.GetEmailSettingsAsync();
        if (!result.Success || result.Data is null)
        {
            _loadError = true;
            return;
        }

        _model.FromAddress = result.Data.FromAddress;
        _model.FromName = result.Data.FromName;
        _model.Smtp.Host = result.Data.Smtp.Host;
        _model.Smtp.Port = result.Data.Smtp.Port;
        _model.Smtp.UseSsl = result.Data.Smtp.UseSsl;
        _model.Smtp.Username = result.Data.Smtp.Username;
        _model.Smtp.Password = result.Data.Smtp.Password;
        _model.SendGrid.ApiKey = result.Data.SendGrid.ApiKey;

        _loaded = true;
    }

    private async Task HandleSave()
    {
        _saving = true;
        try
        {
            var result = await ParameterService.UpdateEmailSettingsAsync(_model);
            if (result.Success)
                Notification.ShowSuccess(L["Msg.ParametersSaved"]);
            else
                Notification.ShowErrors(result.Errors, L["Msg.ParametersSaveFailed"]);
        }
        catch (Exception)
        {
            Notification.ShowError(L["Msg.ParametersSaveFailed"]);
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task OpenTestEmailDialog()
    {
        await DialogService.ShowAsync<TestEmailDialog>(L["Parameters.TestEmailDialogTitle"]);
    }
}
