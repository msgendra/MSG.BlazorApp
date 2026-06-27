using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Audit;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Audit;

public partial class AuditLogList
{
    [Inject] private IAuditLogService AuditLogService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<AuditLogDto> _table = null!;
    private string? _tableFilter;
    private string? _actionFilter;
    private string _userFilter = string.Empty;
    private DateRange _dateRange = new(null, null);
    private IReadOnlyList<string> _availableTables = [];

    protected override async Task OnInitializedAsync()
    {
        _availableTables = await AuditLogService.GetAuditedTableNamesAsync();
    }

    private async Task<TableData<AuditLogDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            return await LoadDataAsync(state, ct);
        }
        catch (OperationCanceledException)
        {
            return new TableData<AuditLogDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task<TableData<AuditLogDto>> LoadDataAsync(TableState state, CancellationToken ct)
    {
        DateTimeOffset? from = _dateRange.Start.HasValue
            ? new DateTimeOffset(_dateRange.Start.Value, TimeSpan.Zero)
            : null;

        DateTimeOffset? to = _dateRange.End.HasValue
            ? new DateTimeOffset(_dateRange.End.Value.Date.AddDays(1).AddTicks(-1), TimeSpan.Zero)
            : null;

        var result = await AuditLogService.GetAuditLogsAsync(
            state.Page,
            state.PageSize,
            tableName: string.IsNullOrEmpty(_tableFilter) ? null : _tableFilter,
            action: string.IsNullOrEmpty(_actionFilter) ? null : _actionFilter,
            userFilter: string.IsNullOrWhiteSpace(_userFilter) ? null : _userFilter,
            from: from,
            to: to,
            sortLabel: state.SortLabel ?? "Timestamp",
            sortDescending: state.SortDirection != SortDirection.Ascending,
            cancellationToken: ct);

        if (!result.Success)
        {
            Notification.ShowError(L["AuditLog.LoadError"]);
            return new TableData<AuditLogDto> { Items = [], TotalItems = 0 };
        }

        return new TableData<AuditLogDto>
        {
            Items = result.Data?.Items.ToList() ?? [],
            TotalItems = result.Data?.TotalCount ?? 0
        };
    }

    private async Task OnTableFilterChanged(string? value)
    {
        _tableFilter = value;
        await _table.ReloadServerData();
    }

    private async Task OnActionFilterChanged(string? value)
    {
        _actionFilter = value;
        await _table.ReloadServerData();
    }

    private async Task OnDateRangeChanged(DateRange range)
    {
        _dateRange = range ?? new DateRange(null, null);
        await _table.ReloadServerData();
    }

    private async Task OpenDetailDialog(AuditLogDto entry)
    {
        var parameters = new DialogParameters<AuditLogDetailDialog> { { x => x.Entry, entry } };
        var options = new DialogOptions { MaxWidth = MaxWidth.Large, FullWidth = true };
        await DialogService.ShowAsync<AuditLogDetailDialog>(L["AuditLog.DetailTitle"], parameters, options);
    }

    private static Color GetActionColor(string action) => action switch
    {
        "Insert" => Color.Success,
        "Delete" => Color.Error,
        "Update" => Color.Warning,
        _ => Color.Default
    };
}
