namespace MSG.BlazorApp.Application.Interfaces;

public interface IImageService
{
    /// <summary>
    /// Center-crops to square, resizes to at most 500×500, and converts to WebP.
    /// Caller is responsible for disposing the returned stream.
    /// </summary>
    Task<Stream> ProcessAvatarAsync(Stream inputStream);
}
