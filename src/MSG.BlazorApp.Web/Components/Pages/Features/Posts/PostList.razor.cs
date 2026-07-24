using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Web.Services;
using MudBlazor;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PostList
{
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private IPostService? _postService;
    private bool _featureDisabled;
    private MudTable<PostListItemDto> _table = default!;
    private string _searchString = string.Empty;

    protected override void OnInitialized()
    {
        _postService = ServiceProvider.GetService<IPostService>();
        _featureDisabled = _postService is null;
    }

    private async Task<TableData<PostListItemDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedPostRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "CreatedAt",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString
            };

            var result = await _postService!.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<PostListItemDto> { Items = [], TotalItems = 0 };

            return new TableData<PostListItemDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<PostListItemDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task DeletePost(PostListItemDto post)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Posts.DeleteConfirmTitle"],
            string.Format(L["Posts.DeleteConfirmMessage"], post.Title),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await _postService!.DeleteAsync(post.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.PostDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
