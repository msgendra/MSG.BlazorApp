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

    private sealed record ConnectionCard(
        string Title,
        LinkedInConnectionType ConnectionType,
        LinkedInConnectionDto? Connection,
        LinkedInCredentialDto? Credential);

    private ILinkedInConnectionService? _connectionService;
    private ILinkedInCredentialService? _credentialService;
    private bool _featureDisabled;
    private List<ConnectionCard> _cards = [];
    private readonly Dictionary<LinkedInConnectionType, string> _clientIdInputs = new();
    private readonly Dictionary<LinkedInConnectionType, string> _clientSecretInputs = new();

    protected override async Task OnInitializedAsync()
    {
        _connectionService = ServiceProvider.GetService<ILinkedInConnectionService>();
        _credentialService = ServiceProvider.GetService<ILinkedInCredentialService>();
        if (_connectionService is null || _credentialService is null)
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
        await RebuildCardsAsync();

        foreach (var card in _cards)
        {
            _clientIdInputs[card.ConnectionType] = card.Credential?.ClientId ?? string.Empty;
            _clientSecretInputs[card.ConnectionType] = string.Empty;
        }
    }

    private async Task RebuildCardsAsync()
    {
        var connectionsResult = await _connectionService!.GetConnectionsAsync();
        var connections = connectionsResult.Success ? connectionsResult.Data! : [];

        var credentialsResult = await _credentialService!.GetAllAsync();
        var credentials = credentialsResult.Success ? credentialsResult.Data! : [];

        _cards =
        [
            new ConnectionCard(
                L["LinkedIn.Connections.PersonalCardTitle"],
                LinkedInConnectionType.Personal,
                connections.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Personal)),
                credentials.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Personal))),
            new ConnectionCard(
                L["LinkedIn.Connections.OrganizationCardTitle"],
                LinkedInConnectionType.Organization,
                connections.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Organization)),
                credentials.FirstOrDefault(c => c.ConnectionType == nameof(LinkedInConnectionType.Organization)))
        ];
    }

    private string GetClientIdInput(LinkedInConnectionType type) => _clientIdInputs.GetValueOrDefault(type, string.Empty);
    private void SetClientIdInput(LinkedInConnectionType type, string value) => _clientIdInputs[type] = value;
    private string GetClientSecretInput(LinkedInConnectionType type) => _clientSecretInputs.GetValueOrDefault(type, string.Empty);
    private void SetClientSecretInput(LinkedInConnectionType type, string value) => _clientSecretInputs[type] = value;

    private static bool CanConnect(ConnectionCard card) =>
        !string.IsNullOrWhiteSpace(card.Credential?.ClientId) && card.Credential.HasClientSecret;

    private async Task SaveCredentials(LinkedInConnectionType connectionType)
    {
        var clientId = GetClientIdInput(connectionType);
        if (string.IsNullOrWhiteSpace(clientId))
        {
            Notification.ShowError(L["LinkedIn.Connections.ClientIdRequired"]);
            return;
        }

        var secretInput = GetClientSecretInput(connectionType);
        var newClientSecret = string.IsNullOrEmpty(secretInput) ? null : secretInput;

        var result = await _credentialService!.SaveAsync(connectionType, clientId, newClientSecret);
        if (result.Success)
        {
            Notification.ShowSuccess(L["LinkedIn.Connections.CredentialsSaved"]);
            await RebuildCardsAsync();
            var savedCard = _cards.First(c => c.ConnectionType == connectionType);
            SetClientIdInput(connectionType, savedCard.Credential?.ClientId ?? clientId);
            SetClientSecretInput(connectionType, string.Empty);
        }
        else
        {
            Notification.ShowError(result.Message ?? L["LinkedIn.Connections.CredentialsSaveError"]);
        }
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
