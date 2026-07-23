using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;

namespace MSG.BlazorApp.Application.Features.LinkedIn;

public interface ILinkedInConnectionService
{
    Task<ServiceResult<string>> BuildAuthorizeUrlAsync(LinkedInConnectionType connectionType, int? organizationId, CancellationToken ct = default);
    Task<ServiceResult> HandleCallbackAsync(string code, string state, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<LinkedInConnectionDto>>> GetConnectionsAsync(CancellationToken ct = default);
    Task<ServiceResult> DisconnectAsync(int connectionId, CancellationToken ct = default);
    Task<ServiceResult<LinkedInConnectionCredentials>> GetActiveCredentialsAsync(int connectionId, CancellationToken ct = default);
    Task RefreshExpiringConnectionsAsync(CancellationToken ct = default);
}

public record LinkedInConnectionCredentials(string AccessToken, string AuthorUrn);
