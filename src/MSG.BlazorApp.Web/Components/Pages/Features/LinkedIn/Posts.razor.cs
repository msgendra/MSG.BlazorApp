using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Features.LinkedIn;

public partial class Posts
{
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private ILinkedInPostService? _postService;
    private ILinkedInConnectionService? _connectionService;
    private bool _featureDisabled;

    private MudTable<LinkedInPostDto> _table = default!;
    private bool _personalConnectionActive;
    private string? _organizationPostsUrl;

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
        if (!result.Success) return;

        _personalConnectionActive = result.Data!.Any(c =>
            c.ConnectionType == nameof(LinkedInConnectionType.Personal) && c.IsActive);

        var organizationConnection = result.Data!.FirstOrDefault(c =>
            c.ConnectionType == nameof(LinkedInConnectionType.Organization) && c.IsActive);
        if (organizationConnection is not null)
        {
            var organizationId = organizationConnection.AuthorUrn[(organizationConnection.AuthorUrn.LastIndexOf(':') + 1)..];
            _organizationPostsUrl = $"https://www.linkedin.com/company/{organizationId}/posts/";
        }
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
