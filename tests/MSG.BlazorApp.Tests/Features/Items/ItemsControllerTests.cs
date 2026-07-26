using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MSG.BlazorApp.Api.Controllers.Features.Items;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Tests.Features.Items;

public class ItemsControllerTests
{
    private readonly Mock<IItemService> _serviceMock = new();
    private readonly ItemsController _sut;

    public ItemsControllerTests()
    {
        _sut = new ItemsController(_serviceMock.Object);
    }

    [Fact]
    public async Task GetPaged_ReturnsOk_WhenSuccessful()
    {
        var paged = new PagedResult<ItemDto> { Items = [], TotalCount = 0, Page = 0, PageSize = 25 };
        _serviceMock.Setup(s => s.GetPagedAsync(It.IsAny<PagedItemRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PagedResult<ItemDto>>.Ok(paged));

        var result = await _sut.GetPaged(new PagedItemRequest(), CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(paged);
    }

    [Fact]
    public async Task GetPaged_ReturnsBadRequest_WhenServiceFails()
    {
        _serviceMock.Setup(s => s.GetPagedAsync(It.IsAny<PagedItemRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PagedResult<ItemDto>>.Fail("boom"));

        var result = await _sut.GetPaged(new PagedItemRequest(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task GetById_ReturnsOk_WhenFound()
    {
        var dto = new ItemDto { Id = 1, Name = "Widget" };
        _serviceMock.Setup(s => s.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemDto>.Ok(dto));

        var result = await _sut.GetById(1, CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(dto);
    }

    [Fact]
    public async Task GetById_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.GetByIdAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemDto>.Fail("Item not found."));

        var result = await _sut.GetById(99, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Create_ReturnsCreatedAtAction_WhenSuccessful()
    {
        var dto = new ItemDto { Id = 5, Name = "Widget" };
        _serviceMock.Setup(s => s.CreateAsync(It.IsAny<CreateItemRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemDto>.Ok(dto));

        var result = await _sut.Create(new CreateItemRequest { Name = "Widget" }, CancellationToken.None);

        var created = result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.ActionName.Should().Be(nameof(ItemsController.GetById));
        created.RouteValues!["id"].Should().Be(5);
        created.Value.Should().Be(dto);
    }

    [Fact]
    public async Task Create_ReturnsForbid_WhenAccessDenied()
    {
        _serviceMock.Setup(s => s.CreateAsync(It.IsAny<CreateItemRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemDto>.Fail("Access denied."));

        var result = await _sut.Create(new CreateItemRequest { Name = "Widget" }, CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task Update_ReturnsBadRequest_WhenRouteAndBodyIdMismatch()
    {
        var result = await _sut.Update(1, new UpdateItemRequest { Id = 2, Name = "Widget" }, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
        _serviceMock.Verify(s => s.UpdateAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_ReturnsNoContent_WhenSuccessful()
    {
        _serviceMock.Setup(s => s.UpdateAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok());

        var result = await _sut.Update(1, new UpdateItemRequest { Id = 1, Name = "Widget" }, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Update_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.UpdateAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Item not found."));

        var result = await _sut.Update(1, new UpdateItemRequest { Id = 1, Name = "Widget" }, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Delete_ReturnsNoContent_WhenSuccessful()
    {
        _serviceMock.Setup(s => s.DeleteAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok());

        var result = await _sut.Delete(1, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.DeleteAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Item not found."));

        var result = await _sut.Delete(1, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }
}
