using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Web.Components.Shared;

internal static class MultimediaCarouselHelpers
{
    /// <summary>
    /// Sorts items by DisplayOrder ascending and clamps the initial index to a valid range.
    /// Returns a sorted read-only list and the clamped index.
    /// </summary>
    internal static (IReadOnlyList<IMultimediaItem> SortedItems, int ClampedIndex) PrepareItems(
        IReadOnlyList<IMultimediaItem> items, int initialIndex)
    {
        var sorted = items.OrderBy(x => x.DisplayOrder).ToList().AsReadOnly();
        var clamped = Math.Clamp(initialIndex, 0, Math.Max(0, sorted.Count - 1));
        return (sorted, clamped);
    }
}
