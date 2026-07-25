using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MSG.BlazorApp.Api.Controllers.Features.Posts;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostsControllerTests
{
    private readonly Mock<IPostService> _serviceMock = new();

    private static IConfiguration ConfigWithFlag(bool enabled) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Features:PostsEnabled"] = enabled.ToString() })
            .Build();

    // Real IServiceProvider (not the mock passed directly) so tests exercise the same
    // GetService<IPostService>() resolution path the controller uses at runtime.
    private IServiceProvider BuildServiceProvider() =>
        new ServiceCollection()
            .AddSingleton(_serviceMock.Object)
            .BuildServiceProvider();

    private PostsController CreateSut(bool enabled = true) =>
        new(BuildServiceProvider(), ConfigWithFlag(enabled));

    [Fact]
    public async Task GetPaged_ReturnsOk_WhenSuccessful()
    {
        var paged = new PagedResult<PostListItemDto> { Items = [], TotalCount = 0, Page = 0, PageSize = 25 };
        _serviceMock.Setup(s => s.GetPagedAsync(It.IsAny<PagedPostRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PagedResult<PostListItemDto>>.Ok(paged));

        var result = await CreateSut().GetPaged(new PagedPostRequest(), CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(paged);
    }

    [Fact]
    public async Task GetPaged_ReturnsNotFound_WhenFeatureDisabled()
    {
        var result = await CreateSut(enabled: false).GetPaged(new PagedPostRequest(), CancellationToken.None);

        result.Should().BeOfType<NotFoundResult>();
        _serviceMock.Verify(s => s.GetPagedAsync(It.IsAny<PagedPostRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetPaged_ReturnsNotFound_WhenServiceNotRegisteredInContainer()
    {
        // Reproduces the C1 root cause: Features:PostsEnabled=true but AddPostsFeature
        // was never called, so IPostService is unresolvable. The controller must
        // degrade to a clean 404 instead of an unhandled DI-activation exception.
        var emptyProvider = new ServiceCollection().BuildServiceProvider();
        var sut = new PostsController(emptyProvider, ConfigWithFlag(enabled: true));

        var result = await sut.GetPaged(new PagedPostRequest(), CancellationToken.None);

        result.Should().BeOfType<NotFoundResult>();
        _serviceMock.Verify(s => s.GetPagedAsync(It.IsAny<PagedPostRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetBySeoUrl_ReturnsOk_WhenFound()
    {
        var dto = new PostDetailDto { Id = Guid.NewGuid(), Title = "Post", SeoUrl = "post" };
        _serviceMock.Setup(s => s.GetBySeoUrlAsync("post", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PostDetailDto>.Ok(dto));

        var result = await CreateSut().GetBySeoUrl("post", CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(dto);
    }

    [Fact]
    public async Task GetBySeoUrl_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.GetBySeoUrlAsync("missing", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PostDetailDto>.Fail("Post not found."));

        var result = await CreateSut().GetBySeoUrl("missing", CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Create_ReturnsCreatedAtAction_WhenSuccessful()
    {
        var id = Guid.NewGuid();
        var dto = new PostDetailDto { Id = id, Title = "Post", SeoUrl = "post" };
        _serviceMock.Setup(s => s.CreateAsync(It.IsAny<CreatePostRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PostDetailDto>.Ok(dto));

        var result = await CreateSut().Create(new CreatePostRequest { Title = "Post", SeoUrl = "post" }, CancellationToken.None);

        var created = result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.ActionName.Should().Be(nameof(PostsController.GetById));
        created.RouteValues!["id"].Should().Be(id);
    }

    [Fact]
    public async Task Update_ReturnsBadRequest_WhenRouteAndBodyIdMismatch()
    {
        var id = Guid.NewGuid();
        var result = await CreateSut().Update(id, new UpdatePostRequest { Id = Guid.NewGuid() }, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
        _serviceMock.Verify(s => s.UpdateAsync(It.IsAny<UpdatePostRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_ReturnsNoContent_WhenSuccessful()
    {
        var id = Guid.NewGuid();
        _serviceMock.Setup(s => s.UpdateAsync(It.IsAny<UpdatePostRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok());

        var result = await CreateSut().Update(id, new UpdatePostRequest { Id = id }, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_ReturnsNoContent_WhenSuccessful()
    {
        var id = Guid.NewGuid();
        _serviceMock.Setup(s => s.DeleteAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok());

        var result = await CreateSut().Delete(id, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_ReturnsNotFound_WhenMissing()
    {
        var id = Guid.NewGuid();
        _serviceMock.Setup(s => s.DeleteAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Post not found."));

        var result = await CreateSut().Delete(id, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }
}
