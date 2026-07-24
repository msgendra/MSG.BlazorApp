using Blazored.FluentValidation;
using Microsoft.AspNetCore.Components;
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
        _model.ValidFrom = _validRange.Start;
        _model.ValidTo = _validRange.End;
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
                Multimedia = _mediaItems
                    .Where(m => !m.IsMarkedForDeletion)
                    .Select(m => new PostMultimediaDto
                    {
                        Name = m.Name,
                        FileUrl = m.ExistingFileUrl ?? m.PreviewSrc ?? string.Empty,
                        MediaType = m.MediaType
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

    // TODO(Task 15): replace with real HandleCreate/HandleSave submission logic.
    // Stub added because the brief's EditForm markup wires OnSubmit="HandleSave"
    // but that method isn't part of this task's code-behind — without a stub the
    // Razor compiler fails with CS0103 (name doesn't exist) / CS1662 on the
    // generated OnSubmit delegate.
    private Task HandleSave()
    {
        return Task.CompletedTask;
    }
}
