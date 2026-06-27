using MSG.BlazorApp.Contracts.Audit;
using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IAuditLogService
{
    Task<ServiceResult<PagedResult<AuditLogDto>>> GetAuditLogsAsync(
        int page,
        int pageSize,
        string? tableName = null,
        string? action = null,
        string? userFilter = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        string sortLabel = "Timestamp",
        bool sortDescending = true,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetAuditedTableNamesAsync();
}
