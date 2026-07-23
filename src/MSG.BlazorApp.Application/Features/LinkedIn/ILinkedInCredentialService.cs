using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;

namespace MSG.BlazorApp.Application.Features.LinkedIn;

public interface ILinkedInCredentialService
{
    Task<ServiceResult<IReadOnlyList<LinkedInCredentialDto>>> GetAllAsync(CancellationToken ct = default);
    Task<ServiceResult> SaveAsync(LinkedInConnectionType connectionType, string clientId, string? newClientSecret, CancellationToken ct = default);
    Task<ServiceResult<LinkedInCredentialSecrets>> GetSecretsAsync(LinkedInConnectionType connectionType, CancellationToken ct = default);
}

public record LinkedInCredentialSecrets(string ClientId, string ClientSecret);
