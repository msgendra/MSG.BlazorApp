using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Features.ItemCategories;

public partial class ItemCategoryCreateDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Inject] private IItemCategoryService ItemCategoryService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly CreateItemCategoryRequest _model = new();
    private IBrowserFile? _pendingFile;
    private MemoryStream? _pendingFileStream;
    private bool _loading;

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

    private async Task HandleCreate()
    {
        _loading = true;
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

            var result = await ItemCategoryService.CreateAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.CategoryCreated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
