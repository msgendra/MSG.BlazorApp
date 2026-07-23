using MSG.BlazorApp.Application.Features.LinkedIn;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInTokenRefreshJob
{
    private readonly ILinkedInConnectionService _connectionService;

    public LinkedInTokenRefreshJob(ILinkedInConnectionService connectionService)
    {
        _connectionService = connectionService;
    }

    public Task RefreshExpiringTokensAsync(CancellationToken ct) =>
        _connectionService.RefreshExpiringConnectionsAsync(ct);
}
