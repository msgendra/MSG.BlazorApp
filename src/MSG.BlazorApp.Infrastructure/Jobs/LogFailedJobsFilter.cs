using Hangfire.States;
using Microsoft.Extensions.Logging;

namespace MSG.BlazorApp.Infrastructure.Jobs;

public class LogFailedJobsFilter : IElectStateFilter
{
    private readonly ILogger<LogFailedJobsFilter> _logger;

    public LogFailedJobsFilter(ILogger<LogFailedJobsFilter> logger)
    {
        _logger = logger;
    }

    public void OnStateElection(ElectStateContext context)
    {
        if (context.CandidateState is not FailedState failedState)
            return;

        _logger.LogError(
            failedState.Exception,
            "Background job {JobId} ({Method}) failed",
            context.BackgroundJob.Id,
            context.BackgroundJob.Job.Method.Name);
    }
}
