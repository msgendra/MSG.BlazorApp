using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public class PostMultimediaService : IPostMultimediaService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<PostMultimediaService> _logger;

    private const string UploadFolder = "Posts";

    private static readonly HashSet<string> AllowedExtensions =
        [".jpg", ".jpeg", ".png", ".webp", ".gif", ".mp4", ".webm", ".mp3", ".wav"];

    public PostMultimediaService(IDbContextFactory<AppDbContext> dbFactory, IWebHostEnvironment env, ILogger<PostMultimediaService> logger)
    {
        _dbFactory = dbFactory;
        _env = env;
        _logger = logger;
    }

    public async Task<ServiceResult<string>> SaveFileAsync(Stream stream, string fileName, CancellationToken ct = default)
    {
        if (!UploadFileValidator.IsAllowedExtension(fileName, AllowedExtensions))
            return ServiceResult<string>.Fail("Unsupported file type.");

        try
        {
            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", UploadFolder);
            Directory.CreateDirectory(uploadsDir);

            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext)) ext = ".bin";

            var savedFile = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(uploadsDir, savedFile);

            await using var fs = File.Create(fullPath);
            await stream.CopyToAsync(fs, ct);

            return ServiceResult<string>.Ok($"/uploads/{UploadFolder}/{savedFile}");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<string>(_logger, ex, nameof(SaveFileAsync)); }
    }

    public async Task<ServiceResult<PostMultimediaDto>> AddAsync(AddPostMultimediaRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var media = new PostMultimedia
            {
                PostId = request.PostId,
                Name = request.Name,
                Description = request.Description,
                FileUrl = request.FileUrl,
                MediaType = request.MediaType,
                DisplayOrder = request.DisplayOrder,
                IsPrimary = request.IsPrimary
            };
            db.PostMultimedia.Add(media);
            await db.SaveChangesAsync(ct);
            return ServiceResult<PostMultimediaDto>.Ok(MapToDto(media));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PostMultimediaDto>(_logger, ex, nameof(AddAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdatePostMultimediaRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var media = await db.PostMultimedia.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (media is null)
                return ServiceResult.Fail("Media not found.");

            media.Name = request.Name;
            media.Description = request.Description;
            media.MediaType = request.MediaType;
            media.DisplayOrder = request.DisplayOrder;
            media.IsPrimary = request.IsPrimary;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var media = await db.PostMultimedia.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (media is null)
                return ServiceResult.Fail("Media not found.");

            TryDeleteFile(media.FileUrl);
            db.PostMultimedia.Remove(media);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<ServiceResult> SetPrimaryAsync(int multimediaId, Guid postId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var mediaList = await db.PostMultimedia.Where(x => x.PostId == postId).ToListAsync(ct);
            foreach (var m in mediaList)
                m.IsPrimary = m.Id == multimediaId;

            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(SetPrimaryAsync)); }
    }

    private void TryDeleteFile(string? fileUrl)
    {
        if (string.IsNullOrEmpty(fileUrl)) return;
        var prefix = $"/uploads/{UploadFolder}/";
        if (!fileUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            var fullPath = Path.Combine(_env.WebRootPath, fileUrl.TrimStart('/'));
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
        catch { /* best-effort cleanup */ }
    }

    private static PostMultimediaDto MapToDto(PostMultimedia m) => new()
    {
        Id = m.Id,
        PostId = m.PostId,
        Name = m.Name,
        Description = m.Description,
        FileUrl = m.FileUrl,
        MediaType = m.MediaType,
        DisplayOrder = m.DisplayOrder,
        IsPrimary = m.IsPrimary
    };
}
