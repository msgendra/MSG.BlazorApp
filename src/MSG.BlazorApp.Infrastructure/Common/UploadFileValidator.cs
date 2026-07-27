namespace MSG.BlazorApp.Infrastructure.Common;

public static class UploadFileValidator
{
    // Client-supplied file names/extensions are not trustworthy on their own (the <InputFile
    // accept=".."> attribute is client-side only) -- every upload path must reject anything
    // outside its feature's actual allow-list before writing to wwwroot, or a same-origin
    // stored-XSS file (e.g. "photo.html") can be served directly by UseStaticFiles().
    public static bool IsAllowedExtension(string fileName, IReadOnlySet<string> allowedExtensions) =>
        allowedExtensions.Contains(Path.GetExtension(fileName).ToLowerInvariant());
}
