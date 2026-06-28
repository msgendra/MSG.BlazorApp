using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Common;

public interface IMultimediaItem
{
    string Name { get; }
    string FileUrl { get; }
    MediaType MediaType { get; }
    int DisplayOrder { get; }
    bool IsPrimary { get; }
}
