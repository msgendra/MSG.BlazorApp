using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Api.Controllers;

namespace MSG.BlazorApp.Tests.Api;

public class HealthControllerTests
{
    [Fact]
    public void Get_ReturnsOkWithStatus()
    {
        var sut = new HealthController();

        var result = sut.Get();

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().BeEquivalentTo(new { status = "ok" });
    }
}
