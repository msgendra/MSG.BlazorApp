using Hangfire;
using Microsoft.Extensions.Configuration;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;

namespace MSG.BlazorApp.Infrastructure.Jobs;

public static class RecurringJobsSetup
{
    public static void RegisterAll(IRecurringJobManager manager, IConfiguration configuration)
    {
        if (configuration.GetValue<bool>("Features:LinkedInEnabled"))
        {
            manager.AddOrUpdate<LinkedInTokenRefreshJob>(
                "linkedin-token-refresh",
                x => x.RefreshExpiringTokensAsync(CancellationToken.None),
                Cron.Daily(hour: 3),
                new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
        }
    }
}
