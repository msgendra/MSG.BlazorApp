using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ItemMultimediaService : IItemMultimediaService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<ItemMultimediaService> _logger;

    private const string UploadFolder = "Items";

    private static readonly HashSet<string> AllowedExtensions =
        [".jpg", ".jpeg", ".png", ".webp", ".gif", ".mp4", ".webm", ".mp3", ".wav", ".pdf", ".docx"];

    public ItemMultimediaService(IDbContextFactory<AppDbContext> dbFactory, IWebHostEnvironment env, ILogger<ItemMultimediaService> logger)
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

    public async Task<ServiceResult<ItemMultimediaDto>> AddAsync(AddItemMultimediaRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var media = new ItemMultimedia
            {
                ItemId = request.ItemId,
                Name = request.Name,
                Description = request.Description,
                FileUrl = request.FileUrl,
                MediaType = request.MediaType,
                DisplayOrder = request.DisplayOrder,
                IsPrimary = request.IsPrimary
            };
            db.ItemMultimedia.Add(media);
            await db.SaveChangesAsync(ct);
            return ServiceResult<ItemMultimediaDto>.Ok(MapToDto(media));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<ItemMultimediaDto>(_logger, ex, nameof(AddAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateItemMultimediaRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var media = await db.ItemMultimedia.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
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
            var media = await db.ItemMultimedia.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (media is null)
                return ServiceResult.Fail("Media not found.");

            TryDeleteFile(media.FileUrl);
            db.ItemMultimedia.Remove(media);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<ServiceResult> ReorderAsync(int itemId, IEnumerable<(int id, int displayOrder)> order, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var mediaList = await db.ItemMultimedia
                .Where(x => x.ItemId == itemId)
                .ToListAsync(ct);

            foreach (var (id, displayOrder) in order)
            {
                var media = mediaList.FirstOrDefault(m => m.Id == id);
                if (media is not null)
                    media.DisplayOrder = displayOrder;
            }

            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(ReorderAsync)); }
    }

    public async Task<ServiceResult> SetPrimaryAsync(int multimediaId, int itemId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var mediaList = await db.ItemMultimedia
                .Where(x => x.ItemId == itemId)
                .ToListAsync(ct);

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

    private static ItemMultimediaDto MapToDto(ItemMultimedia m) => new()
    {
        Id = m.Id,
        ItemId = m.ItemId,
        Name = m.Name,
        Description = m.Description,
        FileUrl = m.FileUrl,
        MediaType = m.MediaType,
        DisplayOrder = m.DisplayOrder,
        IsPrimary = m.IsPrimary
    };
}
