using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInConnectionService : ILinkedInConnectionService
{
    private const string StatePurpose = "MSG.BlazorApp.LinkedIn.OAuthState";
    private const string TokenProtectorPurpose = "MSG.BlazorApp.LinkedIn.Tokens";
    private static readonly TimeSpan StateLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RefreshThreshold = TimeSpan.FromDays(5);

    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILinkedInApiClient _apiClient;
    private readonly ILinkedInCredentialService _credentialService;
    private readonly LinkedInSettings _settings;
    private readonly ITimeLimitedDataProtector _stateProtector;
    private readonly IDataProtector _tokenProtector;
    private readonly ILogger<LinkedInConnectionService> _logger;

    public LinkedInConnectionService(
        IDbContextFactory<AppDbContext> dbFactory,
        ILinkedInApiClient apiClient,
        ILinkedInCredentialService credentialService,
        IOptions<LinkedInSettings> settings,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<LinkedInConnectionService> logger)
    {
        _dbFactory = dbFactory;
        _apiClient = apiClient;
        _credentialService = credentialService;
        _settings = settings.Value;
        _stateProtector = dataProtectionProvider.CreateProtector(StatePurpose).ToTimeLimitedDataProtector();
        _tokenProtector = dataProtectionProvider.CreateProtector(TokenProtectorPurpose);
        _logger = logger;
    }

    public async Task<ServiceResult<string>> BuildAuthorizeUrlAsync(LinkedInConnectionType connectionType, int? organizationId, CancellationToken ct = default)
    {
        var secretsResult = await _credentialService.GetSecretsAsync(connectionType, ct);
        if (!secretsResult.Success)
            return ServiceResult<string>.Fail(secretsResult.Message ?? "Configure a Client ID and Secret for this connection type first.");

        var payload = $"{connectionType}|{organizationId}";
        var state = _stateProtector.Protect(payload, StateLifetime);
        var scope = connectionType == LinkedInConnectionType.Personal
            ? "openid profile w_member_social"
            : "w_organization_social";
        var url = _apiClient.BuildAuthorizeUrl(secretsResult.Data!.ClientId, scope, _settings.RedirectUri, state);
        return ServiceResult<string>.Ok(url);
    }

    public async Task<ServiceResult> HandleCallbackAsync(string code, string state, CancellationToken ct = default)
    {
        string payload;
        try
        {
            payload = _stateProtector.Unprotect(state);
        }
        catch (CryptographicException ex)
        {
            _logger.LogWarning(ex, "LinkedIn OAuth callback received an invalid or expired state value.");
            return ServiceResult.Fail("The connection request expired or was tampered with. Please try connecting again.");
        }

        var parts = payload.Split('|');
        var connectionType = Enum.Parse<LinkedInConnectionType>(parts[0]);
        int? organizationId = parts.Length > 1 && int.TryParse(parts[1], out var orgId) ? orgId : null;

        try
        {
            var secretsResult = await _credentialService.GetSecretsAsync(connectionType, ct);
            if (!secretsResult.Success)
                return ServiceResult.Fail(secretsResult.Message ?? "Configure a Client ID and Secret for this connection type first.");

            var tokenResult = await _apiClient.ExchangeCodeAsync(secretsResult.Data!.ClientId, secretsResult.Data!.ClientSecret, code, _settings.RedirectUri, ct);

            string authorUrn;
            string displayName;
            if (connectionType == LinkedInConnectionType.Personal)
            {
                var userInfo = await _apiClient.GetUserInfoAsync(tokenResult.AccessToken, ct);
                authorUrn = $"urn:li:person:{userInfo.Sub}";
                displayName = userInfo.Name;
            }
            else
            {
                authorUrn = $"urn:li:organization:{organizationId}";
                displayName = $"Organization {organizationId}";
            }

            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var connection = await db.LinkedInConnections
                .FirstOrDefaultAsync(c => c.ConnectionType == connectionType, ct);

            if (connection is null)
            {
                connection = new LinkedInConnection { ConnectionType = connectionType };
                db.LinkedInConnections.Add(connection);
            }

            connection.AuthorUrn = authorUrn;
            connection.DisplayName = displayName;
            connection.AccessTokenProtected = _tokenProtector.Protect(tokenResult.AccessToken);
            connection.RefreshTokenProtected = tokenResult.RefreshToken is null
                ? null
                : _tokenProtector.Protect(tokenResult.RefreshToken);
            connection.AccessTokenExpiresAt = tokenResult.AccessTokenExpiresAt;
            connection.RefreshTokenExpiresAt = tokenResult.RefreshTokenExpiresAt;
            connection.Scopes = tokenResult.Scope;
            connection.IsActive = true;

            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to complete LinkedIn OAuth callback.");
            return ServiceResult.Fail("Failed to connect the LinkedIn account. Please try again.");
        }
    }

    public async Task<ServiceResult<IReadOnlyList<LinkedInConnectionDto>>> GetConnectionsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var connections = await db.LinkedInConnections.AsNoTracking()
                .OrderBy(c => c.ConnectionType)
                .Select(c => new LinkedInConnectionDto
                {
                    Id = c.Id,
                    ConnectionType = c.ConnectionType.ToString(),
                    DisplayName = c.DisplayName,
                    IsActive = c.IsActive,
                    AccessTokenExpiresAt = c.AccessTokenExpiresAt,
                    AuthorUrn = c.AuthorUrn
                })
                .ToListAsync(ct);
            return ServiceResult<IReadOnlyList<LinkedInConnectionDto>>.Ok(connections);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<LinkedInConnectionDto>>(_logger, ex, nameof(GetConnectionsAsync)); }
    }

    public async Task<ServiceResult> DisconnectAsync(int connectionId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var connection = await db.LinkedInConnections.FirstOrDefaultAsync(c => c.Id == connectionId, ct);
            if (connection is null)
                return ServiceResult.Fail("Connection not found.");

            connection.IsActive = false;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DisconnectAsync)); }
    }

    public async Task<ServiceResult<LinkedInConnectionCredentials>> GetActiveCredentialsAsync(int connectionId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var connection = await db.LinkedInConnections.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == connectionId, ct);

            if (connection is null || !connection.IsActive)
                return ServiceResult<LinkedInConnectionCredentials>.Fail("This LinkedIn connection needs to be reconnected.");

            string accessToken;
            try
            {
                accessToken = _tokenProtector.Unprotect(connection.AccessTokenProtected);
            }
            catch (CryptographicException ex)
            {
                _logger.LogWarning(ex, "Failed to decrypt LinkedIn access token for connection {ConnectionId}.", connectionId);
                return ServiceResult<LinkedInConnectionCredentials>.Fail("This LinkedIn connection needs to be reconnected.");
            }

            return ServiceResult<LinkedInConnectionCredentials>.Ok(new LinkedInConnectionCredentials(accessToken, connection.AuthorUrn));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<LinkedInConnectionCredentials>(_logger, ex, nameof(GetActiveCredentialsAsync)); }
    }

    public async Task RefreshExpiringConnectionsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var threshold = DateTimeOffset.UtcNow.Add(RefreshThreshold);

        var expiring = await db.LinkedInConnections
            .Where(c => c.IsActive && c.AccessTokenExpiresAt < threshold)
            .ToListAsync(ct);

        foreach (var connection in expiring)
        {
            if (connection.RefreshTokenProtected is null ||
                (connection.RefreshTokenExpiresAt is not null && connection.RefreshTokenExpiresAt < DateTimeOffset.UtcNow))
            {
                connection.IsActive = false;
                _logger.LogWarning("LinkedIn connection {ConnectionId} has no usable refresh token; marked inactive.", connection.Id);
                continue;
            }

            var secretsResult = await _credentialService.GetSecretsAsync(connection.ConnectionType, ct);
            if (!secretsResult.Success)
            {
                _logger.LogWarning("No LinkedIn credentials configured for connection type {ConnectionType}; connection {ConnectionId} marked inactive.", connection.ConnectionType, connection.Id);
                connection.IsActive = false;
                continue;
            }

            try
            {
                var refreshToken = _tokenProtector.Unprotect(connection.RefreshTokenProtected);
                var tokenResult = await _apiClient.RefreshTokenAsync(secretsResult.Data!.ClientId, secretsResult.Data!.ClientSecret, refreshToken, ct);

                connection.AccessTokenProtected = _tokenProtector.Protect(tokenResult.AccessToken);
                connection.AccessTokenExpiresAt = tokenResult.AccessTokenExpiresAt;
                if (tokenResult.RefreshToken is not null)
                {
                    connection.RefreshTokenProtected = _tokenProtector.Protect(tokenResult.RefreshToken);
                    connection.RefreshTokenExpiresAt = tokenResult.RefreshTokenExpiresAt;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to refresh LinkedIn token for connection {ConnectionId}; marked inactive.", connection.Id);
                connection.IsActive = false;
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
