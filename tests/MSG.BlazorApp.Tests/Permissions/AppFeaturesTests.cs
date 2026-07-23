using FluentAssertions;
using MSG.BlazorApp.Contracts.Permissions;

namespace MSG.BlazorApp.Tests.Permissions;

public class AppFeaturesTests
{
    [Fact]
    public void All_IncludesLinkedIn()
    {
        AppFeatures.All.Should().Contain(AppFeatures.LinkedIn);
    }

    [Fact]
    public void Permission_BuildsDotSeparatedString()
    {
        AppFeatures.Permission(AppFeatures.LinkedIn, AppFeatures.Actions.View)
            .Should().Be("LinkedIn.View");
    }
}
