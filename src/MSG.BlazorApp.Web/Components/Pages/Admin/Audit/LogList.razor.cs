using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Audit;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Audit;

public partial class LogList
{
    [Inject] private ILogFileService LogFileService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<LogEntryDto> _table = null!;
    private string _searchString = string.Empty;
    private string? _selectedLevel;
    private IReadOnlyList<string> _availableLevels = [];

    protected override void OnInitialized()
    {
        _availableLevels = LogFileService.GetAvailableLevels();
    }

    private async Task<TableData<LogEntryDto>> ServerReload(TableState state, CancellationToken ct)
    {
        var result = await LogFileService.GetLogEntriesAsync(
            state.Page,
            state.PageSize,
            string.IsNullOrWhiteSpace(_searchString) ? null : _searchString,
            string.IsNullOrEmpty(_selectedLevel) ? null : _selectedLevel,
            state.SortLabel ?? "Timestamp",
            state.SortDirection != SortDirection.Ascending,
            ct);

        if (!result.Success)
        {
            Notification.ShowError(L["Audit.LoadError"]);
            return new TableData<LogEntryDto> { Items = [], TotalItems = 0 };
        }

        return new TableData<LogEntryDto>
        {
            Items = result.Data?.Items.ToList() ?? [],
            TotalItems = result.Data?.TotalCount ?? 0
        };
    }

    private async Task OnLevelChanged(string? value)
    {
        _selectedLevel = value;
        await _table.ReloadServerData();
    }

    private async Task OpenDetailDialog(LogEntryDto entry)
    {
        var parameters = new DialogParameters<LogDetailDialog> { { x => x.Entry, entry } };
        var options = new DialogOptions { MaxWidth = MaxWidth.Large, FullWidth = true };
        await DialogService.ShowAsync<LogDetailDialog>(L["Audit.DetailTitle"], parameters, options);
    }

    private static Color GetLevelColor(string level) => level switch
    {
        "ERR" or "FTL" => Color.Error,
        "WRN" => Color.Warning,
        "INF" => Color.Info,
        _ => Color.Default
    };
}
