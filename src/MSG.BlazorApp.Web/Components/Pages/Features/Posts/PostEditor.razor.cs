using Blazored.FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Web.Components.Shared;
using MSG.BlazorApp.Web.Services;
using MudBlazor;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PostEditor
{
    [Parameter] public Guid? Id { get; set; }

    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private IPostService? _postService;
    private IPostMultimediaService? _multimediaService;
    private IPostTemplateRenderer? _templateRenderer;
    private IDocumentTextExtractor? _documentTextExtractor;
    private bool _featureDisabled;

    private FluentValidationValidator _fluentValidator = default!;

    private readonly UpdatePostRequest _model = new();
    private List<MediaUploadItem> _mediaItems = [];
    private IReadOnlyList<string> _templateIds = [];
    private string? _templatePreviewHtml;
    private bool _previewLoading;
    private string _title = string.Empty;
    private bool _initializing = true;
    private bool _saving;
    private DateRange _validRange = new(null, null);
    private IBrowserFile? _pendingDocument;

    protected override async Task OnInitializedAsync()
    {
        _postService = ServiceProvider.GetService<IPostService>();
        _multimediaService = ServiceProvider.GetService<IPostMultimediaService>();
        _templateRenderer = ServiceProvider.GetService<IPostTemplateRenderer>();
        _documentTextExtractor = ServiceProvider.GetService<IDocumentTextExtractor>();

        if (_postService is null || _multimediaService is null || _templateRenderer is null || _documentTextExtractor is null)
        {
            _featureDisabled = true;
            _initializing = false;
            return;
        }

        _templateIds = _templateRenderer.GetAvailableTemplateIds();

        if (Id.HasValue)
        {
            _title = L["Posts.EditTitle"];
            var result = await _postService.GetByIdAsync(Id.Value);
            if (!result.Success || result.Data is null)
            {
                Notification.ShowError(L["Posts.LoadError"]);
                Navigation.NavigateTo("/content/posts");
                return;
            }

            var post = result.Data;
            _model.Id = post.Id;
            _model.Title = post.Title;
            _model.SeoUrl = post.SeoUrl;
            _model.ShortDescription = post.ShortDescription;
            _model.ContentHtml = post.ContentHtml;
            _model.Status = post.Status;
            _model.ValidFrom = post.ValidFrom;
            _model.ValidTo = post.ValidTo;
            _model.Author = post.Author;
            _model.Language = post.Language;
            _model.SelectedTemplateId = post.SelectedTemplateId;
            _model.MetaTitle = post.Seo.MetaTitle;
            _model.MetaDescription = post.Seo.MetaDescription;
            _model.MetaKeywords = post.Seo.MetaKeywords;
            _model.CanonicalUrl = post.Seo.CanonicalUrl;
            _model.OgImageUrl = post.Seo.OgImageUrl;
            _validRange = new DateRange(post.ValidFrom, post.ValidTo);

            _mediaItems = post.Multimedia.Select(m => new MediaUploadItem
            {
                ExistingId = m.Id,
                ExistingFileUrl = m.FileUrl,
                Name = m.Name,
                Description = m.Description,
                MediaType = m.MediaType,
                DisplayOrder = m.DisplayOrder,
                IsPrimary = m.IsPrimary
            }).ToList();
        }
        else
        {
            _title = L["Posts.CreateTitle"];
        }

        _initializing = false;
    }

    private void OnValidRangeChanged(DateRange? range)
    {
        _validRange = range ?? new DateRange(null, null);
        // MudDateRangePicker yields DateTime.Kind=Unspecified; Npgsql rejects that for
        // timestamptz columns ("only UTC is supported"). Tag as UTC without shifting the
        // clock value, matching the AuditLogList.razor.cs convention for the same picker.
        _model.ValidFrom = _validRange.Start.HasValue
            ? DateTime.SpecifyKind(_validRange.Start.Value, DateTimeKind.Utc)
            : null;
        _model.ValidTo = _validRange.End.HasValue
            ? DateTime.SpecifyKind(_validRange.End.Value, DateTimeKind.Utc)
            : null;
    }

    private void OnTitleChanged(string title)
    {
        _model.Title = title;
        if (Id is null)
            _model.SeoUrl = SlugFromTitle(title);
    }

    private static string SlugFromTitle(string title)
    {
        var lowered = title.Trim().ToLowerInvariant();
        var slug = System.Text.RegularExpressions.Regex.Replace(lowered, @"[^a-z0-9\s-]", "");
        slug = System.Text.RegularExpressions.Regex.Replace(slug, @"[\s-]+", "-").Trim('-');
        return slug;
    }

    private async Task RefreshTemplatePreview()
    {
        if (string.IsNullOrEmpty(_model.SelectedTemplateId))
        {
            _templatePreviewHtml = null;
            return;
        }

        _previewLoading = true;
        try
        {
            var previewDto = new PostDetailDto
            {
                Title = _model.Title,
                Author = _model.Author,
                ContentHtml = _model.ContentHtml,
                // A not-yet-saved post has no real CreatedAt yet -- "now" is the closest
                // honest stand-in for what the template will show once the post is saved.
                CreatedAt = DateTime.UtcNow,
                Multimedia = _mediaItems
                    .Where(m => !m.IsMarkedForDeletion)
                    .Select(m => new PostMultimediaDto
                    {
                        Name = m.Name,
                        FileUrl = m.ExistingFileUrl ?? m.PreviewSrc ?? string.Empty,
                        MediaType = m.MediaType,
                        IsPrimary = m.IsPrimary
                    }).ToList()
            };
            _templatePreviewHtml = await _templateRenderer!.RenderAsync(_model.SelectedTemplateId, previewDto);
        }
        catch (FileNotFoundException)
        {
            _templatePreviewHtml = null;
        }
        finally
        {
            _previewLoading = false;
        }
    }

    private async Task HandleSave()
    {
        if (!await _fluentValidator.ValidateAsync())
            return;

        _saving = true;
        try
        {
            if (Id.HasValue)
                await HandleUpdate();
            else
                await HandleCreate();
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task HandleCreate()
    {
        var uploadedMedia = new List<(MediaUploadItem item, string fileUrl)>();
        foreach (var media in _mediaItems.Where(m => m.PendingFileStream is not null))
        {
            var uploadResult = await _multimediaService!.SaveFileAsync(media.PendingFileStream!, media.PendingFile!.Name);
            if (!uploadResult.Success)
            {
                Notification.ShowError(uploadResult.Message ?? L["Errors.GenericError"]);
                return;
            }
            uploadedMedia.Add((media, uploadResult.Data!));
        }

        var createRequest = new CreatePostRequest
        {
            Title = _model.Title,
            SeoUrl = _model.SeoUrl,
            ShortDescription = _model.ShortDescription,
            ContentHtml = _model.ContentHtml,
            Status = _model.Status,
            ValidFrom = _model.ValidFrom,
            ValidTo = _model.ValidTo,
            Author = _model.Author,
            Language = _model.Language,
            SelectedTemplateId = _model.SelectedTemplateId,
            MetaTitle = _model.MetaTitle,
            MetaDescription = _model.MetaDescription,
            MetaKeywords = _model.MetaKeywords,
            CanonicalUrl = _model.CanonicalUrl,
            OgImageUrl = _model.OgImageUrl
        };

        var postResult = await _postService!.CreateAsync(createRequest);
        if (!postResult.Success || postResult.Data is null)
        {
            Notification.ShowError(postResult.Message ?? L["Errors.GenericError"]);
            return;
        }

        var postId = postResult.Data.Id;
        foreach (var (media, fileUrl) in uploadedMedia)
        {
            await _multimediaService!.AddAsync(new AddPostMultimediaRequest
            {
                PostId = postId,
                Name = media.Name,
                Description = media.Description,
                FileUrl = fileUrl,
                MediaType = media.MediaType,
                DisplayOrder = media.DisplayOrder,
                IsPrimary = media.IsPrimary
            });
        }

        // The initial CreateAsync pre-render ran before any multimedia existed for this
        // post (media rows need the real PostId, which only exists after create). Now
        // that the uploaded media is attached, re-render once so PreRenderedLiquidHtml
        // (and its `post.multimedia` loop) picks up the images.
        if (!string.IsNullOrEmpty(_model.SelectedTemplateId) && uploadedMedia.Count > 0)
        {
            _model.Id = postId;
            await _postService!.UpdateAsync(_model);
        }

        Notification.ShowSuccess(L["Msg.PostCreated"]);
        Navigation.NavigateTo("/content/posts");
    }

    private async Task HandleUpdate()
    {
        foreach (var media in _mediaItems.Where(m => m.IsMarkedForDeletion && m.ExistingId.HasValue))
        {
            await _multimediaService!.DeleteAsync(media.ExistingId!.Value);
        }

        foreach (var media in _mediaItems.Where(m => !m.IsMarkedForDeletion && m.PendingFileStream is not null))
        {
            var uploadResult = await _multimediaService!.SaveFileAsync(media.PendingFileStream!, media.PendingFile!.Name);
            if (!uploadResult.Success)
            {
                Notification.ShowError(uploadResult.Message ?? L["Errors.GenericError"]);
                return;
            }

            await _multimediaService!.AddAsync(new AddPostMultimediaRequest
            {
                PostId = Id!.Value,
                Name = media.Name,
                Description = media.Description,
                FileUrl = uploadResult.Data!,
                MediaType = media.MediaType,
                DisplayOrder = media.DisplayOrder,
                IsPrimary = media.IsPrimary
            });
        }

        foreach (var media in _mediaItems.Where(m => !m.IsMarkedForDeletion && m.ExistingId.HasValue))
        {
            await _multimediaService!.UpdateAsync(new UpdatePostMultimediaRequest
            {
                Id = media.ExistingId!.Value,
                Name = media.Name,
                Description = media.Description,
                MediaType = media.MediaType,
                DisplayOrder = media.DisplayOrder,
                IsPrimary = media.IsPrimary
            });
        }

        var postResult = await _postService!.UpdateAsync(_model);
        if (postResult.Success)
        {
            Notification.ShowSuccess(L["Msg.PostUpdated"]);
            Navigation.NavigateTo("/content/posts");
        }
        else
        {
            Notification.ShowError(postResult.Message ?? L["Errors.GenericError"]);
        }
    }

    private void OnDocumentSelected(IBrowserFile file) => _pendingDocument = file;

    private async Task ImportDocument()
    {
        if (_pendingDocument is null) return;

        try
        {
            await using var stream = _pendingDocument.OpenReadStream(maxAllowedSize: 20 * 1024 * 1024);
            var text = await _documentTextExtractor!.ExtractPlainTextAsync(stream, _pendingDocument.Name);

            var paragraphs = text.Split(
                [Environment.NewLine + Environment.NewLine], StringSplitOptions.RemoveEmptyEntries);
            var html = string.Join(string.Empty, paragraphs.Select(p => $"<p>{System.Net.WebUtility.HtmlEncode(p)}</p>"));

            _model.ContentHtml += html;
            Notification.ShowSuccess(L["Posts.ImportSuccess"]);
        }
        catch (NotSupportedException)
        {
            Notification.ShowError(L["Posts.ImportUnsupportedFormat"]);
        }
        finally
        {
            _pendingDocument = null;
        }
    }
}
