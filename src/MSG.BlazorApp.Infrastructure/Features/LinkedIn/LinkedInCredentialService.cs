using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInCredentialService : ILinkedInCredentialService
{
    private const string TokenProtectorPurpose = "MSG.BlazorApp.LinkedIn.Tokens";

    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IDataProtector _protector;
    private readonly ILogger<LinkedInCredentialService> _logger;

    public LinkedInCredentialService(
        IDbContextFactory<AppDbContext> dbFactory,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<LinkedInCredentialService> logger)
    {
        _dbFactory = dbFactory;
        _protector = dataProtectionProvider.CreateProtector(TokenProtectorPurpose);
        _logger = logger;
    }

    public async Task<ServiceResult<IReadOnlyList<LinkedInCredentialDto>>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var credentials = await db.LinkedInCredentials.AsNoTracking()
                .Select(c => new LinkedInCredentialDto
                {
                    ConnectionType = c.ConnectionType.ToString(),
                    ClientId = c.ClientId,
                    HasClientSecret = c.ClientSecretProtected != null
                })
                .ToListAsync(ct);
            return ServiceResult<IReadOnlyList<LinkedInCredentialDto>>.Ok(credentials);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<LinkedInCredentialDto>>(_logger, ex, nameof(GetAllAsync)); }
    }

    public async Task<ServiceResult> SaveAsync(LinkedInConnectionType connectionType, string clientId, string? newClientSecret, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var credential = await db.LinkedInCredentials.FirstOrDefaultAsync(c => c.ConnectionType == connectionType, ct);

            if (credential is null && string.IsNullOrEmpty(newClientSecret))
                return ServiceResult.Fail("A Client Secret is required the first time you configure this connection type.");

            if (credential is null)
            {
                credential = new LinkedInCredential { ConnectionType = connectionType };
                db.LinkedInCredentials.Add(credential);
            }

            credential.ClientId = clientId;
            if (!string.IsNullOrEmpty(newClientSecret))
            {
                credential.ClientSecretProtected = _protector.Protect(newClientSecret);
            }

            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(SaveAsync)); }
    }

    public async Task<ServiceResult<LinkedInCredentialSecrets>> GetSecretsAsync(LinkedInConnectionType connectionType, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var credential = await db.LinkedInCredentials.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ConnectionType == connectionType, ct);

            if (credential is null || string.IsNullOrEmpty(credential.ClientSecretProtected))
                return ServiceResult<LinkedInCredentialSecrets>.Fail("Configure a Client ID and Secret for this connection type first.");

            string clientSecret;
            try
            {
                clientSecret = _protector.Unprotect(credential.ClientSecretProtected);
            }
            catch (CryptographicException ex)
            {
                _logger.LogWarning(ex, "Failed to decrypt LinkedIn Client Secret for connection type {ConnectionType}.", connectionType);
                return ServiceResult<LinkedInCredentialSecrets>.Fail("Configure a Client ID and Secret for this connection type first.");
            }

            return ServiceResult<LinkedInCredentialSecrets>.Ok(new LinkedInCredentialSecrets(credential.ClientId, clientSecret));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<LinkedInCredentialSecrets>(_logger, ex, nameof(GetSecretsAsync)); }
    }
}
