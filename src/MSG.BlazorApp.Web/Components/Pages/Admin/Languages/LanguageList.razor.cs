using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Languages;

public partial class LanguageList
{
    [Inject] private ILanguageService LanguageService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<LanguageDto> _table = default!;
    private string _searchString = string.Empty;

    private async Task<TableData<LanguageDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedLanguageRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "Name",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString
            };

            var result = await LanguageService.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<LanguageDto> { Items = [], TotalItems = 0 };

            return new TableData<LanguageDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<LanguageDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task OpenFormDialog(int? languageId)
    {
        var title = languageId is null ? L["Languages.CreateTitle"] : L["Languages.EditTitle"];
        var parameters = new DialogParameters<LanguageFormDialog>
        {
            { x => x.LanguageId, languageId }
        };
        var dialog = await DialogService.ShowAsync<LanguageFormDialog>(title, parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task ToggleEnabled(LanguageDto language, bool newValue)
    {
        var request = new UpdateLanguageRequest
        {
            Id = language.Id,
            Name = language.Name,
            Code = language.Code,
            IsEnabled = newValue
        };
        var result = await LanguageService.UpdateAsync(request);
        if (result.Success)
            await _table.ReloadServerData();
        else
            Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
    }

    private async Task DeleteLanguage(LanguageDto language)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Languages.DeleteConfirmTitle"],
            string.Format(L["Languages.DeleteConfirmMessage"], language.Name),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await LanguageService.DeleteAsync(language.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.LanguageDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
