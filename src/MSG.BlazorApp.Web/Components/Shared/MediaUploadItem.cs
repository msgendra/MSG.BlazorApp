using Microsoft.AspNetCore.Components.Forms;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Web.Components.Shared;

public sealed class MediaUploadItem
{
    public int? ExistingId { get; set; }
    public string? ExistingFileUrl { get; set; }
    public IBrowserFile? PendingFile { get; set; }
    public MemoryStream? PendingFileStream { get; set; }
    public string? PreviewSrc { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsMarkedForDeletion { get; set; }
}
