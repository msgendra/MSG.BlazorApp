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

public partial class Connections
{
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    [SupplyParameterFromQuery] private int? Connected { get; set; }
    [SupplyParameterFromQuery] private int? Error { get; set; }

    private sealed record ConnectionCard(string Title, LinkedInConnectionType ConnectionType, LinkedInConnectionDto? Connection);

    private ILinkedInConnectionService? _connectionService;
    private bool _featureDisabled;
    private List<ConnectionCard> _cards = [];

    protected override async Task OnInitializedAsync()
    {
        _connectionService = ServiceProvider.GetService<ILinkedInConnectionService>();
        if (_connectionService is null)
        {
            _featureDisabled = true;
            return;
        }

        if (Connected == 1) Notification.ShowSuccess(L["LinkedIn.Connections.ConnectSuccess"]);
        if (Error == 1) Notification.ShowError(L["LinkedIn.Connections.ConnectError"]);

        await LoadConnectionsAsync();
    }

    private async Task LoadConnectionsAsync()
    {
        var result = await _connectionService!.GetConnectionsAsync();
        var connections = result.Success ? result.Data! : [];

        _cards =
        [
            new ConnectionCard(
                L["LinkedIn.Connections.PersonalCardTitle"],
                LinkedInConnectionType.Personal,
                connections.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Personal))),
            new ConnectionCard(
                L["LinkedIn.Connections.OrganizationCardTitle"],
                LinkedInConnectionType.Organization,
                connections.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Organization)))
        ];
    }

    private async Task Connect(LinkedInConnectionType connectionType)
    {
        if (connectionType == LinkedInConnectionType.Personal)
        {
            Navigation.NavigateTo("/linkedin/connect/personal", forceLoad: true);
            return;
        }

        var parameters = new DialogParameters { ["ContentText"] = L["LinkedIn.Connections.OrganizationIdPrompt"] };
        var dialog = await DialogService.ShowAsync<LinkedInOrganizationIdDialog>(L["LinkedIn.Connections.ConnectOrganization"], parameters);
        var dialogResult = await dialog.Result;

        if (dialogResult is { Canceled: false, Data: int organizationId })
        {
            Navigation.NavigateTo($"/linkedin/connect/organization?organizationId={organizationId}", forceLoad: true);
        }
    }

    private async Task Disconnect(int connectionId)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["LinkedIn.Connections.Disconnect"],
            L["LinkedIn.Connections.Disconnect"],
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed != true) return;

        var result = await _connectionService!.DisconnectAsync(connectionId);
        if (result.Success)
        {
            Notification.ShowSuccess(L["LinkedIn.Connections.ConnectSuccess"]);
            await LoadConnectionsAsync();
        }
        else
        {
            Notification.ShowError(result.Message ?? L["LinkedIn.Connections.ConnectError"]);
        }
    }
}
