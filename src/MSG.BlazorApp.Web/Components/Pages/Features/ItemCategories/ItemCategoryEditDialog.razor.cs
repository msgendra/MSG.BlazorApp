using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Features.ItemCategories;

public partial class ItemCategoryEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public int CategoryId { get; set; }

    [Inject] private IItemCategoryService ItemCategoryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly UpdateItemCategoryRequest _model = new();
    private IBrowserFile? _pendingFile;
    private MemoryStream? _pendingFileStream;
    private bool _loading = true;
    private bool _loadError;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var result = await ItemCategoryService.GetByIdAsync(CategoryId);
            if (result.Success && result.Data is not null)
            {
                _model.Id = result.Data.Id;
                _model.Name = result.Data.Name;
                _model.Description = result.Data.Description;
                _model.ImageUrl = result.Data.ImageUrl;
                _model.IsActive = result.Data.IsActive;
            }
            else
            {
                _loadError = true;
            }
        }
        catch
        {
            _loadError = true;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task OnFileSelected(IBrowserFile file)
    {
        _pendingFile = file;
        _pendingFileStream = new MemoryStream();
        using var stream = file.OpenReadStream(maxAllowedSize: 5L * 1024 * 1024);
        await stream.CopyToAsync(_pendingFileStream);
        _pendingFileStream.Position = 0;
    }

    private void OnFileCleared()
    {
        _pendingFile = null;
        _pendingFileStream = null;
        _model.ImageUrl = null;
    }

    private async Task HandleUpdate()
    {
        _saving = true;
        try
        {
            if (_pendingFileStream is not null)
            {
                var imageResult = await ItemCategoryService.SaveImageAsync(_pendingFileStream, _pendingFile!.Name);
                if (!imageResult.Success)
                {
                    Notification.ShowError(imageResult.Message ?? L["Errors.GenericError"]);
                    return;
                }
                _model.ImageUrl = imageResult.Data;
            }

            var result = await ItemCategoryService.UpdateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CategoryUpdated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
