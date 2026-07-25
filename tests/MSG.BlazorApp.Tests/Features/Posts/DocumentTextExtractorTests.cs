using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using FluentAssertions;
using MSG.BlazorApp.Infrastructure.Features.Posts;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Writer;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class DocumentTextExtractorTests
{
    private readonly DocumentTextExtractor _sut = new();

    private static MemoryStream BuildDocx(params string[] paragraphs)
    {
        var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, autoSave: false))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = new Body();
            foreach (var text in paragraphs)
                body.AppendChild(new Paragraph(new Run(new Text(text))));
            mainPart.Document.AppendChild(body);
            mainPart.Document.Save();
        }
        ms.Position = 0;
        return ms;
    }

    private static MemoryStream BuildPdf(string text)
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        page.AddText(text, 12, new UglyToad.PdfPig.Core.PdfPoint(25, 700), font);
        return new MemoryStream(builder.Build());
    }

    [Fact]
    public async Task ExtractPlainTextAsync_Docx_ExtractsAllParagraphs()
    {
        using var stream = BuildDocx("First paragraph.", "Second paragraph.");

        var result = await _sut.ExtractPlainTextAsync(stream, "sample.docx", CancellationToken.None);

        result.Should().Contain("First paragraph.");
        result.Should().Contain("Second paragraph.");
    }

    [Fact]
    public async Task ExtractPlainTextAsync_Pdf_ExtractsText()
    {
        using var stream = BuildPdf("Hello from PDF");

        var result = await _sut.ExtractPlainTextAsync(stream, "sample.pdf", CancellationToken.None);

        result.Should().Contain("Hello from PDF");
    }

    [Fact]
    public async Task ExtractPlainTextAsync_UnsupportedExtension_Throws()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var act = async () => await _sut.ExtractPlainTextAsync(stream, "sample.txt", CancellationToken.None);

        await act.Should().ThrowAsync<NotSupportedException>();
    }

    [Fact]
    public async Task ExtractPlainTextAsync_Pdf_WorksWithNonSeekableStream()
    {
        // IBrowserFile.OpenReadStream() in Blazor Server returns a forward-only stream
        // (CanSeek = false) -- PdfPig's PdfDocument.Open requires seeking, so the
        // extractor must buffer the input itself rather than assume a seekable stream.
        using var source = BuildPdf("Hello from PDF");
        using var nonSeekable = new ForwardOnlyStream(source);

        var result = await _sut.ExtractPlainTextAsync(nonSeekable, "sample.pdf", CancellationToken.None);

        result.Should().Contain("Hello from PDF");
    }

    [Fact]
    public async Task ExtractPlainTextAsync_Docx_WorksWithNonSeekableStream()
    {
        using var source = BuildDocx("First paragraph.");
        using var nonSeekable = new ForwardOnlyStream(source);

        var result = await _sut.ExtractPlainTextAsync(nonSeekable, "sample.docx", CancellationToken.None);

        result.Should().Contain("First paragraph.");
    }

    /// <summary>Minimal forward-only stream reproducing Blazor Server's IBrowserFile.OpenReadStream() (CanSeek = false).</summary>
    private sealed class ForwardOnlyStream(Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => inner.ReadAsync(buffer, offset, count, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() { }
    }
}
