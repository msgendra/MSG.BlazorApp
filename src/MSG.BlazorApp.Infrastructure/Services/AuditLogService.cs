using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Audit;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class AuditLogService : IAuditLogService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILogger<AuditLogService> _logger;

    public AuditLogService(IDbContextFactory<AppDbContext> dbFactory, ILogger<AuditLogService> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<AuditLogDto>>> GetAuditLogsAsync(
        int page,
        int pageSize,
        string? tableName = null,
        string? action = null,
        string? userFilter = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        string sortLabel = "Timestamp",
        bool sortDescending = true,
        CancellationToken cancellationToken = default)
    {
        await using var _db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        try
        {
            var query = _db.AuditLogs.AsNoTracking();

            if (!string.IsNullOrEmpty(tableName))
                query = query.Where(a => a.TableName == tableName);

            if (!string.IsNullOrEmpty(action) && Enum.TryParse<AuditAction>(action, out var actionEnum))
            {
                query = actionEnum == AuditAction.Delete
                    ? query.Where(a => a.Action == AuditAction.Delete || a.Action == AuditAction.SoftDelete)
                    : query.Where(a => a.Action == actionEnum);
            }

            if (from.HasValue)
                query = query.Where(a => a.Timestamp >= from.Value);

            if (to.HasValue)
                query = query.Where(a => a.Timestamp <= to.Value);

            if (!string.IsNullOrEmpty(userFilter))
            {
                var matchingUserIds = await _db.Users.AsNoTracking()
                    .Where(u => u.Email!.Contains(userFilter))
                    .Select(u => u.Id)
                    .ToListAsync(cancellationToken);

                query = query.Where(a => a.UserId != null && matchingUserIds.Contains(a.UserId));
            }

            IQueryable<AuditLog> sorted = (sortLabel, sortDescending) switch
            {
                ("TableName", true)  => query.OrderByDescending(a => a.TableName),
                ("TableName", false) => query.OrderBy(a => a.TableName),
                ("Action", true)     => query.OrderByDescending(a => a.Action),
                ("Action", false)    => query.OrderBy(a => a.Action),
                (_, true)            => query.OrderByDescending(a => a.Timestamp),
                _                    => query.OrderBy(a => a.Timestamp)
            };

            var totalCount = await query.CountAsync(cancellationToken);

            var pageItems = await sorted
                .Skip(page * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            var userIds = pageItems
                .Select(a => a.UserId)
                .Where(id => id is not null)
                .Distinct()
                .ToList();

            var userEmails = userIds.Count > 0
                ? await _db.Users.AsNoTracking()
                    .Where(u => userIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => u.Email, cancellationToken)
                : [];

            var dtos = pageItems.Select(a => new AuditLogDto
            {
                Id = a.Id,
                TableName = a.TableName,
                Action = a.Action == AuditAction.SoftDelete ? nameof(AuditAction.Delete) : a.Action.ToString(),
                Timestamp = a.Timestamp,
                UserDisplay = a.UserId is null ? null : userEmails.GetValueOrDefault(a.UserId),
                EntityId = a.EntityId,
                OldValues = a.OldValues,
                NewValues = a.NewValues,
                ChangedPropertiesCount = a.Action == AuditAction.Update
                    ? CountChangedProperties(a.OldValues, a.NewValues)
                    : CountJsonProperties(a.NewValues ?? a.OldValues)
            }).ToList();

            return ServiceResult<PagedResult<AuditLogDto>>.Ok(new PagedResult<AuditLogDto>
            {
                Items = dtos,
                TotalCount = totalCount,
                Page = page + 1,
                PageSize = pageSize
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<PagedResult<AuditLogDto>>(_logger, ex, nameof(GetAuditLogsAsync));
        }
    }

    public async Task<IReadOnlyList<string>> GetAuditedTableNamesAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.AuditLogs.AsNoTracking()
            .Select(a => a.TableName)
            .Distinct()
            .OrderBy(t => t)
            .ToListAsync();
    }

    private static int CountChangedProperties(string? oldJson, string? newJson)
    {
        if (oldJson is null || newJson is null) return 0;
        try
        {
            var oldDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(oldJson);
            var newDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(newJson);

            if (oldDict is null || newDict is null) return 0;

            var allKeys = new HashSet<string>(oldDict.Keys);
            allKeys.UnionWith(newDict.Keys);

            return allKeys.Count(key =>
            {
                var oldStr = oldDict.TryGetValue(key, out var ov) ? FormatElement(ov) : null;
                var newStr = newDict.TryGetValue(key, out var nv) ? FormatElement(nv) : null;
                return oldStr != newStr;
            });
        }
        catch
        {
            return 0;
        }
    }

    private static int CountJsonProperties(string? json)
    {
        if (json is null) return 0;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.EnumerateObject().Count();
        }
        catch
        {
            return 0;
        }
    }

    private static string? FormatElement(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Null => null,
        JsonValueKind.Undefined => null,
        _ => element.ToString()
    };
}
