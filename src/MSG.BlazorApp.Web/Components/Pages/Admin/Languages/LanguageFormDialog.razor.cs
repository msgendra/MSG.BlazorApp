using Blazored.FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Languages;

public partial class LanguageFormDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Parameter] public int? LanguageId { get; set; }

    [Inject] private ILanguageService LanguageService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private FluentValidationValidator _fluentValidator = default!;
    private readonly UpdateLanguageRequest _model = new();
    private bool _loading;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        if (LanguageId is null)
        {
            _model.IsEnabled = true;
            return;
        }

        _loading = true;
        var result = await LanguageService.GetByIdAsync(LanguageId.Value);
        if (!result.Success || result.Data is null)
        {
            Notification.ShowError(L["Languages.LoadError"]);
            MudDialog.Cancel();
            return;
        }

        _model.Id = result.Data.Id;
        _model.Name = result.Data.Name;
        _model.Code = result.Data.Code;
        _model.IsEnabled = result.Data.IsEnabled;
        _loading = false;
    }

    private async Task HandleSubmit()
    {
        if (!await _fluentValidator.ValidateAsync())
            return;

        _saving = true;
        try
        {
            if (LanguageId is null)
                await HandleCreate();
            else
                await HandleUpdate();
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task HandleCreate()
    {
        var request = new CreateLanguageRequest
        {
            Name = _model.Name,
            Code = _model.Code,
            IsEnabled = _model.IsEnabled
        };

        var result = await LanguageService.CreateAsync(request);
        if (result.Success)
        {
            Notification.ShowSuccess(L["Msg.LanguageCreated"]);
            MudDialog.Close(DialogResult.Ok(true));
        }
        else
        {
            Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
        }
    }

    private async Task HandleUpdate()
    {
        var result = await LanguageService.UpdateAsync(_model);
        if (result.Success)
        {
            Notification.ShowSuccess(L["Msg.LanguageUpdated"]);
            MudDialog.Close(DialogResult.Ok(true));
        }
        else
        {
            Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
