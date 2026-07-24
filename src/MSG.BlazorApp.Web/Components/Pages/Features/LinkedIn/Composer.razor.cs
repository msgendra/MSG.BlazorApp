using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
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
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private ILinkedInPostService? _postService;
    private ILinkedInConnectionService? _connectionService;
    private bool _featureDisabled;

    private const long MaxImageSizeBytes = 10 * 1024 * 1024;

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

        Navigation.NavigateTo("/admin/linkedin/posts");
    }
}
