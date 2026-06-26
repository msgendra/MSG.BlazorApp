using FluentAssertions;
using ImageMagick;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class ImageServiceTests
{
    private readonly ImageService _sut = new();

    /// <summary>Simulates Blazor's BrowserFileStream which is non-seekable.</summary>
    private sealed class NonSeekableStream(Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }

    private static MemoryStream CreateImage(uint width, uint height, MagickFormat format = MagickFormat.Jpeg)
    {
        var settings = new MagickReadSettings { Width = width, Height = height };
        using var image = new MagickImage("xc:steelblue", settings);
        var stream = new MemoryStream();
        image.Write(stream, format);
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public async Task ProcessAvatarAsync_LargeImage_ResizesTo500x500()
    {
        await using var input = CreateImage(1200, 1200);
        await using var result = await _sut.ProcessAvatarAsync(input);

        using var output = new MagickImage(result);
        output.Width.Should().Be(500);
        output.Height.Should().Be(500);
    }

    [Fact]
    public async Task ProcessAvatarAsync_SmallImage_DoesNotUpscale()
    {
        await using var input = CreateImage(200, 200);
        await using var result = await _sut.ProcessAvatarAsync(input);

        using var output = new MagickImage(result);
        output.Width.Should().Be(200);
        output.Height.Should().Be(200);
    }

    [Fact]
    public async Task ProcessAvatarAsync_LandscapeImage_CropsToSquare()
    {
        await using var input = CreateImage(800, 400);
        await using var result = await _sut.ProcessAvatarAsync(input);

        using var output = new MagickImage(result);
        output.Width.Should().Be(output.Height);
    }

    [Fact]
    public async Task ProcessAvatarAsync_PortraitImage_CropsToSquare()
    {
        await using var input = CreateImage(400, 800);
        await using var result = await _sut.ProcessAvatarAsync(input);

        using var output = new MagickImage(result);
        output.Width.Should().Be(output.Height);
    }

    [Fact]
    public async Task ProcessAvatarAsync_NonSquareLargeImage_CropsAndResizesTo500x500()
    {
        await using var input = CreateImage(1600, 900);
        await using var result = await _sut.ProcessAvatarAsync(input);

        using var output = new MagickImage(result);
        output.Width.Should().Be(500);
        output.Height.Should().Be(500);
    }

    [Fact]
    public async Task ProcessAvatarAsync_AlwaysOutputsWebP()
    {
        await using var input = CreateImage(300, 300, MagickFormat.Png);
        await using var result = await _sut.ProcessAvatarAsync(input);

        using var output = new MagickImage(result);
        output.Format.Should().Be(MagickFormat.WebP);
    }

    [Fact]
    public async Task ProcessAvatarAsync_ExactlyAtMaxSize_IsNotResized()
    {
        await using var input = CreateImage(500, 500);
        await using var result = await _sut.ProcessAvatarAsync(input);

        using var output = new MagickImage(result);
        output.Width.Should().Be(500);
        output.Height.Should().Be(500);
    }

    [Fact]
    public async Task ProcessAvatarAsync_ReturnsReadableStream()
    {
        await using var input = CreateImage(300, 300);
        await using var result = await _sut.ProcessAvatarAsync(input);

        result.CanRead.Should().BeTrue();
        result.Position.Should().Be(0);
    }

    [Fact]
    public async Task ProcessAvatarAsync_NonSeekableInput_ProcessesSuccessfully()
    {
        // Simulates Blazor's BrowserFileStream which cannot seek
        using var seekable = CreateImage(600, 400);
        await using var nonSeekable = new NonSeekableStream(seekable);

        await using var result = await _sut.ProcessAvatarAsync(nonSeekable);

        using var output = new MagickImage(result);
        output.Format.Should().Be(MagickFormat.WebP);
        output.Width.Should().Be(output.Height);
    }
}
