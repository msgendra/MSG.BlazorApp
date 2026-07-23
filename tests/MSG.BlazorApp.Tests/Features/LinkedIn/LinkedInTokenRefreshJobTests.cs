using Moq;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class LinkedInTokenRefreshJobTests
{
    [Fact]
    public async Task RefreshExpiringTokensAsync_DelegatesToConnectionService()
    {
        var connectionService = new Mock<ILinkedInConnectionService>();
        var sut = new LinkedInTokenRefreshJob(connectionService.Object);

        await sut.RefreshExpiringTokensAsync(CancellationToken.None);

        connectionService.Verify(s => s.RefreshExpiringConnectionsAsync(CancellationToken.None), Times.Once);
    }
}
