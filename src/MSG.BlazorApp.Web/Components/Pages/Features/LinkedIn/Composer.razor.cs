using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Features.LinkedIn;

public partial class Composer
{
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;

    private ILinkedInPostService? _postService;
    private ILinkedInConnectionService? _connectionService;
    private bool _featureDisabled;

    private const long MaxImageSizeBytes = 10 * 1024 * 1024;

    private MudTable<LinkedInPostDto> _table = default!;
    private CreateLinkedInPostRequest _request = new();
    private IReadOnlyList<Contracts.LinkedIn.LinkedInConnectionDto> _connections = [];
    private int _imageUploadKey;

    protected override async Task OnInitializedAsync()
    {
        _postService = ServiceProvider.GetService<ILinkedInPostService>();
        _connectionService = ServiceProvider.GetService<ILinkedInConnectionService>();
        if (_postService is null || _connectionService is null)
        {
            _featureDisabled = true;
            return;
        }

        var result = await _connectionService.GetConnectionsAsync();
        _connections = result.Success
            ? result.Data!.Where(c => c.IsActive).ToList()
            : [];
    }

    private void ToggleConnection(int connectionId, bool selected)
    {
        if (selected) _request.ConnectionIds.Add(connectionId);
        else _request.ConnectionIds.Remove(connectionId);
    }

    private async Task OnImageSelected(IBrowserFile file)
    {
        using var stream = file.OpenReadStream(maxAllowedSize: MaxImageSizeBytes);
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream);
        _request.ImageBytes = memoryStream.ToArray();
        _request.ImageFileName = file.Name;
    }

    private void OnImageCleared()
    {
        _request.ImageBytes = null;
        _request.ImageFileName = null;
    }

    private async Task Publish()
    {
        var result = await _postService!.PublishAsync(_request);
        if (!result.Success)
        {
            Notification.ShowError(result.Message ?? L["LinkedIn.Composer.PublishPartialFailure"]);
            return;
        }

        var failedCount = result.Data!.Count(p => p.Status == "Failed");
        if (failedCount == 0)
            Notification.ShowSuccess(L["LinkedIn.Composer.PublishSuccess"]);
        else
            Notification.ShowError(L["LinkedIn.Composer.PublishPartialFailure"]);

        _request = new CreateLinkedInPostRequest();
        _imageUploadKey++;
        await _table.ReloadServerData();
    }

    private async Task DeletePost(LinkedInPostDto post)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["LinkedIn.Composer.DeleteConfirmTitle"],
            string.Format(L["LinkedIn.Composer.DeleteConfirmMessage"], post.ConnectionDisplayName),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed != true) return;

        var result = await _postService!.DeleteAsync(post.Id);
        if (result.Success)
        {
            Notification.ShowSuccess(L["LinkedIn.Composer.DeleteSuccess"]);
            await _table.ReloadServerData();
        }
        else
        {
            Notification.ShowError(result.Message ?? L["LinkedIn.Composer.DeleteError"]);
        }
    }

    private async Task<TableData<LinkedInPostDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedLinkedInPostRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = "PublishedAt",
                SortAscending = false
            };

            var result = await _postService!.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<LinkedInPostDto> { Items = [], TotalItems = 0 };

            return new TableData<LinkedInPostDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<LinkedInPostDto> { Items = [], TotalItems = 0 };
        }
    }
}
