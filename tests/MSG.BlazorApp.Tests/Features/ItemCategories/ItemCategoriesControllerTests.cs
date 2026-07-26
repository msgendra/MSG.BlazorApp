using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MSG.BlazorApp.Api.Controllers.Features.ItemCategories;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.ItemCategories;

namespace MSG.BlazorApp.Tests.Features.ItemCategories;

public class ItemCategoriesControllerTests
{
    private readonly Mock<IItemCategoryService> _serviceMock = new();
    private readonly ItemCategoriesController _sut;

    public ItemCategoriesControllerTests()
    {
        _sut = new ItemCategoriesController(_serviceMock.Object);
    }

    [Fact]
    public async Task GetPaged_ReturnsOk_WhenSuccessful()
    {
        var paged = new PagedResult<ItemCategoryDto> { Items = [], TotalCount = 0, Page = 0, PageSize = 25 };
        _serviceMock.Setup(s => s.GetPagedAsync(It.IsAny<PagedItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PagedResult<ItemCategoryDto>>.Ok(paged));

        var result = await _sut.GetPaged(new PagedItemCategoryRequest(), CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(paged);
    }

    [Fact]
    public async Task GetPaged_ReturnsBadRequest_WhenServiceFails()
    {
        _serviceMock.Setup(s => s.GetPagedAsync(It.IsAny<PagedItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PagedResult<ItemCategoryDto>>.Fail("boom"));

        var result = await _sut.GetPaged(new PagedItemCategoryRequest(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task GetById_ReturnsOk_WhenFound()
    {
        var dto = new ItemCategoryDto { Id = 1, Name = "Books" };
        _serviceMock.Setup(s => s.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemCategoryDto>.Ok(dto));

        var result = await _sut.GetById(1, CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(dto);
    }

    [Fact]
    public async Task GetById_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.GetByIdAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemCategoryDto>.Fail("Category not found."));

        var result = await _sut.GetById(99, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Create_ReturnsCreatedAtAction_WhenSuccessful()
    {
        var dto = new ItemCategoryDto { Id = 5, Name = "Books" };
        _serviceMock.Setup(s => s.CreateAsync(It.IsAny<CreateItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemCategoryDto>.Ok(dto));

        var result = await _sut.Create(new CreateItemCategoryRequest { Name = "Books" }, CancellationToken.None);

        var created = result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.ActionName.Should().Be(nameof(ItemCategoriesController.GetById));
        created.RouteValues!["id"].Should().Be(5);
        created.Value.Should().Be(dto);
    }

    [Fact]
    public async Task Create_ReturnsForbid_WhenAccessDenied()
    {
        _serviceMock.Setup(s => s.CreateAsync(It.IsAny<CreateItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<ItemCategoryDto>.Fail("Access denied."));

        var result = await _sut.Create(new CreateItemCategoryRequest { Name = "Books" }, CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task Update_ReturnsBadRequest_WhenRouteAndBodyIdMismatch()
    {
        var result = await _sut.Update(1, new UpdateItemCategoryRequest { Id = 2, Name = "Books" }, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
        _serviceMock.Verify(s => s.UpdateAsync(It.IsAny<UpdateItemCategoryRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_ReturnsNoContent_WhenSuccessful()
    {
        _serviceMock.Setup(s => s.UpdateAsync(It.IsAny<UpdateItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok());

        var result = await _sut.Update(1, new UpdateItemCategoryRequest { Id = 1, Name = "Books" }, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Update_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.UpdateAsync(It.IsAny<UpdateItemCategoryRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Category not found."));

        var result = await _sut.Update(1, new UpdateItemCategoryRequest { Id = 1, Name = "Books" }, CancellationToken.None);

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
    public async Task Delete_ReturnsConflict_WhenHasRelatedItems()
    {
        _serviceMock.Setup(s => s.DeleteAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Cannot delete a category that has related items."));

        var result = await _sut.Delete(1, CancellationToken.None);

        result.Should().BeOfType<ConflictObjectResult>();
    }

    [Fact]
    public async Task Delete_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.DeleteAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Category not found."));

        var result = await _sut.Delete(1, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }
}
