using Blazored.FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Components.Shared;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Items;

public partial class ItemForm
{
    [Parameter] public int? Id { get; set; }

    [Inject] private IItemService ItemService { get; set; } = default!;
    [Inject] private IItemMultimediaService MultimediaService { get; set; } = default!;
    [Inject] private ICurrencyService CurrencyService { get; set; } = default!;
    [Inject] private IItemCategoryService CategoryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private FluentValidationValidator _fluentValidator = default!;

    private readonly UpdateItemRequest _model = new();
    private List<MediaUploadItem> _mediaItems = [];
    private List<ItemCategoryDto> _categories = [];
    private List<CurrencyDto> _currencies = [];
    private string _title = string.Empty;
    private bool _initializing = true;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        var catTask = CategoryService.GetAllAsync();
        var curTask = CurrencyService.GetEnabledAsync();

        await Task.WhenAll(catTask, curTask);

        var catResult = await catTask;
        if (catResult.Success && catResult.Data is not null)
            _categories = [.. catResult.Data];

        var curResult = await curTask;
        if (curResult.Success && curResult.Data is not null)
            _currencies = [.. curResult.Data];

        if (Id.HasValue)
        {
            _title = L["Items.EditTitle"];
            var result = await ItemService.GetByIdAsync(Id.Value);
            if (!result.Success || result.Data is null)
            {
                Notification.ShowError(L["Items.LoadError"]);
                Navigation.NavigateTo("/catalog/items");
                return;
            }

            var item = result.Data;
            _model.Id = item.Id;
            _model.Name = item.Name;
            _model.Description = item.Description;
            _model.CurrencyId = item.CurrencyId;
            _model.Price = item.Price;
            _model.CategoryId = item.CategoryId;
            _model.IsActive = item.IsActive;

            _mediaItems = item.Multimedia.Select((m, i) => new MediaUploadItem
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
            _title = L["Items.CreateTitle"];
        }

        _initializing = false;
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
        // Upload all pending files first; abort on first failure
        var uploadedMedia = new List<(MediaUploadItem item, string fileUrl)>();
        foreach (var media in _mediaItems.Where(m => m.PendingFileStream is not null))
        {
            var uploadResult = await MultimediaService.SaveFileAsync(media.PendingFileStream!, media.PendingFile!.Name);
            if (!uploadResult.Success)
            {
                Notification.ShowError(uploadResult.Message ?? L["Errors.GenericError"]);
                return;
            }
            uploadedMedia.Add((media, uploadResult.Data!));
        }

        var createRequest = new CreateItemRequest
        {
            Name = _model.Name,
            Description = _model.Description,
            CurrencyId = _model.CurrencyId,
            Price = _model.Price,
            CategoryId = _model.CategoryId,
            IsActive = _model.IsActive
        };

        var itemResult = await ItemService.CreateAsync(createRequest);
        if (!itemResult.Success || itemResult.Data is null)
        {
            Notification.ShowError(itemResult.Message ?? L["Errors.GenericError"]);
            return;
        }

        var itemId = itemResult.Data.Id;
        var anyFailure = false;

        foreach (var (media, fileUrl) in uploadedMedia)
        {
            var addResult = await MultimediaService.AddAsync(new AddItemMultimediaRequest
            {
                ItemId = itemId,
                Name = media.Name,
                Description = media.Description,
                FileUrl = fileUrl,
                MediaType = media.MediaType,
                DisplayOrder = media.DisplayOrder,
                IsPrimary = media.IsPrimary
            });
            if (!addResult.Success)
                anyFailure = true;
        }

        // CreateAsync already evicted the public cache, but that happened before the images above
        // were attached -- a visitor hitting /items in that window would have cached a card with
        // no cover image for the full cache lifetime. Re-evict now that the item is complete.
        if (uploadedMedia.Count > 0)
            await ItemService.EvictPublicCacheAsync();

        if (anyFailure)
        {
            Notification.ShowError(L["Errors.GenericError"]);
            Navigation.NavigateTo("/catalog/items");
        }
        else
        {
            Notification.ShowSuccess(L["Msg.ItemCreated"]);
            Navigation.NavigateTo("/catalog/items");
        }
    }

    private async Task HandleUpdate()
    {
        // Delete items marked for deletion
        foreach (var media in _mediaItems.Where(m => m.IsMarkedForDeletion && m.ExistingId.HasValue))
        {
            await MultimediaService.DeleteAsync(media.ExistingId!.Value);
        }

        // Upload and add new pending files
        foreach (var media in _mediaItems.Where(m => !m.IsMarkedForDeletion && m.PendingFileStream is not null))
        {
            var uploadResult = await MultimediaService.SaveFileAsync(media.PendingFileStream!, media.PendingFile!.Name);
            if (!uploadResult.Success)
            {
                Notification.ShowError(uploadResult.Message ?? L["Errors.GenericError"]);
                return;
            }

            await MultimediaService.AddAsync(new AddItemMultimediaRequest
            {
                ItemId = Id!.Value,
                Name = media.Name,
                Description = media.Description,
                FileUrl = uploadResult.Data!,
                MediaType = media.MediaType,
                DisplayOrder = media.DisplayOrder,
                IsPrimary = media.IsPrimary
            });
        }

        // Update existing (not deleted) multimedia
        foreach (var media in _mediaItems.Where(m => !m.IsMarkedForDeletion && m.ExistingId.HasValue))
        {
            await MultimediaService.UpdateAsync(new UpdateItemMultimediaRequest
            {
                Id = media.ExistingId!.Value,
                Name = media.Name,
                Description = media.Description,
                MediaType = media.MediaType,
                DisplayOrder = media.DisplayOrder,
                IsPrimary = media.IsPrimary
            });
        }

        var itemResult = await ItemService.UpdateAsync(_model);
        if (itemResult.Success)
        {
            Notification.ShowSuccess(L["Msg.ItemUpdated"]);
            Navigation.NavigateTo("/catalog/items");
        }
        else
        {
            Notification.ShowError(itemResult.Message ?? L["Errors.GenericError"]);
        }
    }
}
