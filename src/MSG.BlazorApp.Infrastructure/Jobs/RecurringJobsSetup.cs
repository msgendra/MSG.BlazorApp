using Hangfire;

namespace MSG.BlazorApp.Infrastructure.Jobs;

public static class RecurringJobsSetup
{
    public static void RegisterAll(IRecurringJobManager manager)
    {
        // No recurring jobs registered yet — add future jobs here, e.g.:
        // manager.AddOrUpdate<IReportService>(
        //     "daily-report",
        //     x => x.GenerateDailyReportAsync(CancellationToken.None),
        //     Cron.Daily(hour: 2),
        //     new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
    }
}
