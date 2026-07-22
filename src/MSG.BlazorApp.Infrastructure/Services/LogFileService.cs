using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Audit;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Infrastructure.Common;

namespace MSG.BlazorApp.Infrastructure.Services;

public partial class LogFileService : ILogFileService
{
    private readonly string _logDirectory;
    private readonly ILogger<LogFileService> _logger;
    private static readonly string[] _levels = ["ERR", "FTL", "WRN", "INF", "DBG", "VRB"];

    [GeneratedRegex(@"^(?<ts>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2}) \[(?<lvl>VRB|DBG|INF|WRN|ERR|FTL)\] (?<msg>.+)$")]
    private static partial Regex EntryStartPattern();

    public LogFileService(IHostEnvironment env, IConfiguration configuration, ILogger<LogFileService> logger)
    {
        _logDirectory = ResolveLogDirectory(env, configuration);
        _logger = logger;
    }

    public IReadOnlyList<string> GetAvailableLevels() => _levels;

    public Task<ServiceResult<PagedResult<LogEntryDto>>> GetLogEntriesAsync(
        int page, int pageSize, string? searchTerm = null, string? level = null,
        string sortLabel = "Timestamp", bool sortDescending = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            IEnumerable<LogEntryDto> entries = ReadAllEntries(cancellationToken);

            if (!string.IsNullOrWhiteSpace(level))
                entries = entries.Where(e => e.Level.Equals(level, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(searchTerm))
                entries = entries.Where(e =>
                    e.Message.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                    e.FileName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                    (e.Exception?.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) == true));

            entries = sortLabel switch
            {
                "Level" => sortDescending ? entries.OrderByDescending(e => e.Level) : entries.OrderBy(e => e.Level),
                "Message" => sortDescending ? entries.OrderByDescending(e => e.Message) : entries.OrderBy(e => e.Message),
                _ => sortDescending ? entries.OrderByDescending(e => e.Timestamp) : entries.OrderBy(e => e.Timestamp)
            };

            var list = entries.ToList();
            var totalCount = list.Count;
            var items = list.Skip(page * pageSize).Take(pageSize).ToList();

            return Task.FromResult(ServiceResult<PagedResult<LogEntryDto>>.Ok(new PagedResult<LogEntryDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page + 1,
                PageSize = pageSize
            }));
        }
        catch (OperationCanceledException)
        {
            return Task.FromResult(ServiceResult<PagedResult<LogEntryDto>>.Fail("Operation cancelled."));
        }
        catch (Exception ex)
        {
            return Task.FromResult(ServiceExecution.LogAndFail<PagedResult<LogEntryDto>>(_logger, ex, nameof(GetLogEntriesAsync)));
        }
    }

    private List<LogEntryDto> ReadAllEntries(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(_logDirectory))
            return [];

        var cutoff = DateTimeOffset.UtcNow.AddMonths(-3);

        var logFiles = Directory.GetFiles(_logDirectory, "log-*.txt")
            .Select(f => (Path: f, Date: ParseFileDate(Path.GetFileNameWithoutExtension(f))))
            .Where(x => x.Date.HasValue && x.Date.Value >= cutoff)
            .OrderByDescending(x => x.Date!.Value)
            .Select(x => x.Path)
            .ToList();

        var all = new List<LogEntryDto>();
        foreach (var file in logFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            all.AddRange(ParseFile(file));
        }
        return all;
    }

    private static List<LogEntryDto> ParseFile(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        var pattern = EntryStartPattern();
        var result = new List<LogEntryDto>();

        var currentTimestamp = DateTimeOffset.MinValue;
        var currentLevel = string.Empty;
        var currentMessage = string.Empty;
        var exceptionLines = new List<string>();
        var hasEntry = false;

        foreach (var line in ReadLinesShared(filePath))
        {
            var match = pattern.Match(line);
            if (match.Success)
            {
                if (hasEntry)
                    result.Add(BuildEntry(fileName, currentTimestamp, currentLevel, currentMessage, exceptionLines));

                hasEntry = true;
                currentTimestamp = ParseTimestamp(match.Groups["ts"].Value);
                currentLevel = match.Groups["lvl"].Value;
                currentMessage = match.Groups["msg"].Value;
                exceptionLines.Clear();
            }
            else if (hasEntry && !string.IsNullOrWhiteSpace(line))
            {
                exceptionLines.Add(line);
            }
        }

        if (hasEntry)
            result.Add(BuildEntry(fileName, currentTimestamp, currentLevel, currentMessage, exceptionLines));

        return result;
    }

    private static LogEntryDto BuildEntry(string fileName, DateTimeOffset ts, string level, string message, List<string> exLines) =>
        new()
        {
            FileName = fileName,
            Timestamp = ts,
            Level = level,
            Message = message,
            Exception = exLines.Count > 0 ? string.Join(Environment.NewLine, exLines) : null
        };

    private static string[] ReadLinesShared(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
            lines.Add(line);
        return [.. lines];
    }

    private static DateTimeOffset? ParseFileDate(string nameWithoutExtension)
    {
        if (nameWithoutExtension.Length < 12) return null;
        var datePart = nameWithoutExtension[^8..];
        return DateTimeOffset.TryParseExact(datePart, "yyyyMMdd", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out var date) ? date : null;
    }

    private static DateTimeOffset ParseTimestamp(string value) =>
        DateTimeOffset.TryParseExact(value, "yyyy-MM-dd HH:mm:ss.fff zzz",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
            ? dt
            : DateTimeOffset.MinValue;

    private static string ResolveLogDirectory(IHostEnvironment env, IConfiguration configuration)
    {
        string? configuredPath = null;
        foreach (var child in configuration.GetSection("Serilog:WriteTo").GetChildren())
        {
            if (string.Equals(child["Name"], "File", StringComparison.OrdinalIgnoreCase))
            {
                configuredPath = child["Args:path"];
                break;
            }
        }

        var directory = string.IsNullOrEmpty(configuredPath)
            ? "Logs"
            : Path.GetDirectoryName(configuredPath) ?? "Logs";

        return Path.IsPathRooted(directory)
            ? directory
            : Path.Combine(env.ContentRootPath, directory);
    }
}
