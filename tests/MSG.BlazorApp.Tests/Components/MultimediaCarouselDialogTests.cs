using FluentAssertions;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Domain.Enums;
using MSG.BlazorApp.Web.Components.Shared;

namespace MSG.BlazorApp.Tests.Components;

/// <summary>
/// Tests for MultimediaCarouselDialog sort and index-clamp logic,
/// exercised through the internal MultimediaCarouselHelpers.PrepareItems helper.
/// bUnit is not set up in this project, so component lifecycle (OnParametersSet)
/// is covered indirectly via the extracted helper method.
/// </summary>
public class MultimediaCarouselDialogTests
{
    private static ItemMultimediaDto MakeItem(int displayOrder) =>
        new()
        {
            Id = displayOrder,
            ItemId = 1,
            Name = $"Item{displayOrder}",
            FileUrl = $"/uploads/Items/file{displayOrder}.jpg",
            MediaType = MediaType.Image,
            DisplayOrder = displayOrder,
            IsPrimary = false
        };

    [Fact]
    public void PrepareItems_SortsByDisplayOrderAscending_RegardlessOfInputOrder()
    {
        // Arrange: items supplied in order 3, 1, 2
        var items = new List<IMultimediaItem>
        {
            MakeItem(3),
            MakeItem(1),
            MakeItem(2)
        };

        // Act
        var (sorted, _) = MultimediaCarouselHelpers.PrepareItems(items, 0);

        // Assert: sorted by DisplayOrder ascending → 1, 2, 3
        sorted.Select(x => x.DisplayOrder).Should().ContainInOrder(1, 2, 3);
    }

    [Fact]
    public void PrepareItems_ClampsIndex_WhenInitialIndexExceedsListLength()
    {
        // Empty list + InitialIndex=5 → clampedIndex = 0
        var emptyResult = MultimediaCarouselHelpers.PrepareItems([], initialIndex: 5);
        emptyResult.ClampedIndex.Should().Be(0);

        // 2-item list + InitialIndex=10 → clampedIndex = 1 (last valid index)
        var twoItems = new List<IMultimediaItem> { MakeItem(0), MakeItem(1) };
        var twoResult = MultimediaCarouselHelpers.PrepareItems(twoItems, initialIndex: 10);
        twoResult.ClampedIndex.Should().Be(1);
    }
}
