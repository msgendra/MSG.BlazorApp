using MSG.BlazorApp.Contracts.Audit;
using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Application.Interfaces;

public interface ILogFileService
{
    Task<ServiceResult<PagedResult<LogEntryDto>>> GetLogEntriesAsync(
        int page,
        int pageSize,
        string? searchTerm = null,
        string? level = null,
        string sortLabel = "Timestamp",
        bool sortDescending = true,
        CancellationToken cancellationToken = default);

    IReadOnlyList<string> GetAvailableLevels();
}
