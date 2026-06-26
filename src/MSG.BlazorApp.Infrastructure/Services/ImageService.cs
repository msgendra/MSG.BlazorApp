using ImageMagick;
using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ImageService : IImageService
{
    private const uint AvatarMaxSize = 500;
    private const uint AvatarQuality = 85;

    public async Task<Stream> ProcessAvatarAsync(Stream inputStream)
    {
        // BrowserFileStream (Blazor) is non-seekable; ImageMagick needs a seekable stream
        // to detect the format from magic bytes, so always copy first.
        using var buffer = new MemoryStream();
        await inputStream.CopyToAsync(buffer);
        buffer.Position = 0;

        using var image = new MagickImage(buffer);

        // Center-crop to the largest square that fits
        var size = Math.Min(image.Width, image.Height);
        image.Crop(size, size, Gravity.Center);

        // Downscale only — never upscale images smaller than 500×500
        if (image.Width > AvatarMaxSize)
        {
            image.Resize(new MagickGeometry(AvatarMaxSize, AvatarMaxSize)
            {
                IgnoreAspectRatio = true
            });
        }

        image.Format = MagickFormat.WebP;
        image.Quality = AvatarQuality;

        var output = new MemoryStream();
        await image.WriteAsync(output);
        output.Position = 0;
        return output;
    }
}
