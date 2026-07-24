using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using MSG.BlazorApp.Application.Features.Posts;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public class DocumentTextExtractor : IDocumentTextExtractor
{
    public Task<string> ExtractPlainTextAsync(Stream fileStream, string fileName, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".docx" => Task.FromResult(ExtractDocx(fileStream)),
            ".pdf" => Task.FromResult(ExtractPdf(fileStream)),
            _ => throw new NotSupportedException($"Unsupported document extension '{ext}'. Only .docx and .pdf are supported.")
        };
    }

    private static string ExtractDocx(Stream stream)
    {
        using var doc = WordprocessingDocument.Open(stream, isEditable: false);
        var body = doc.MainDocumentPart?.Document.Body
            ?? throw new InvalidOperationException("The .docx file has no document body.");

        var paragraphs = body.Elements<Paragraph>()
            .Select(p => p.InnerText)
            .Where(t => !string.IsNullOrWhiteSpace(t));

        return string.Join(Environment.NewLine + Environment.NewLine, paragraphs);
    }

    private static string ExtractPdf(Stream stream)
    {
        using var document = PdfDocument.Open(stream);
        var pages = document.GetPages()
            .Select(page => ContentOrderTextExtractor.GetText(page))
            .Where(t => !string.IsNullOrWhiteSpace(t));

        return string.Join(Environment.NewLine + Environment.NewLine, pages);
    }
}
