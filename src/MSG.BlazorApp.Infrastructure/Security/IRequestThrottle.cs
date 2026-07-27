namespace MSG.BlazorApp.Infrastructure.Security;

public interface IRequestThrottle
{
    /// <summary>Returns false once <paramref name="maxAttempts"/> have already been recorded for
    /// <paramref name="key"/> within the trailing <paramref name="window"/>; otherwise records
    /// this attempt and returns true.</summary>
    bool IsAllowed(string key, int maxAttempts, TimeSpan window);
}
