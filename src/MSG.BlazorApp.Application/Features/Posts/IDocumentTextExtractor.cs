namespace MSG.BlazorApp.Application.Features.Posts;

public interface IDocumentTextExtractor
{
    Task<string> ExtractPlainTextAsync(Stream fileStream, string fileName, CancellationToken ct = default);
}
