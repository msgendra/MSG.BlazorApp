using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ParameterService : IParameterService
{
    private const string EmailSettingsGroupKey = "EmailSettings";
    private const string EmailSettingsCacheKey = "parameters:EmailSettings";

    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly HybridCache _cache;
    private readonly IDataProtector _protector;
    private readonly ILogger<ParameterService> _logger;

    public ParameterService(
        IDbContextFactory<AppDbContext> dbFactory,
        HybridCache cache,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<ParameterService> logger)
    {
        _dbFactory = dbFactory;
        _cache = cache;
        _protector = dataProtectionProvider.CreateProtector("MSG.BlazorApp.Parameters.EmailSettings");
        _logger = logger;
    }

    public async Task<ServiceResult<EmailSettingsDto>> GetEmailSettingsAsync(CancellationToken ct = default)
    {
        try
        {
            var dto = await _cache.GetOrCreateAsync(
                EmailSettingsCacheKey,
                async token => await LoadAndDecryptAsync(token),
                tags: ["parameters", EmailSettingsCacheKey],
                cancellationToken: ct);

            return ServiceResult<EmailSettingsDto>.Ok(dto);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<EmailSettingsDto>(_logger, ex, nameof(GetEmailSettingsAsync)); }
    }

    public async Task<ServiceResult> UpdateEmailSettingsAsync(EmailSettingsDto dto, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var encrypted = new EmailSettingsDto
            {
                FromAddress = dto.FromAddress,
                FromName = dto.FromName,
                Smtp = new SmtpSettingsDto
                {
                    Host = dto.Smtp.Host,
                    Port = dto.Smtp.Port,
                    UseSsl = dto.Smtp.UseSsl,
                    Username = dto.Smtp.Username,
                    Password = Protect(dto.Smtp.Password)
                },
                SendGrid = new SendGridSettingsDto { ApiKey = Protect(dto.SendGrid.ApiKey) }
            };

            var json = JsonSerializer.Serialize(encrypted);

            var parameter = await db.Parameters.FirstOrDefaultAsync(p => p.GroupKey == EmailSettingsGroupKey, ct);
            if (parameter is null)
            {
                parameter = new Parameter { GroupKey = EmailSettingsGroupKey, JsonValue = json };
                db.Parameters.Add(parameter);
            }
            else
            {
                parameter.JsonValue = json;
            }

            await db.SaveChangesAsync(ct);
            await _cache.RemoveByTagAsync(EmailSettingsCacheKey, ct);

            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateEmailSettingsAsync)); }
    }

    private async Task<EmailSettingsDto> LoadAndDecryptAsync(CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var parameter = await db.Parameters.AsNoTracking()
            .FirstOrDefaultAsync(p => p.GroupKey == EmailSettingsGroupKey, ct);

        if (parameter is null) return new EmailSettingsDto();

        var dto = JsonSerializer.Deserialize<EmailSettingsDto>(parameter.JsonValue) ?? new EmailSettingsDto();

        return new EmailSettingsDto
        {
            FromAddress = dto.FromAddress,
            FromName = dto.FromName,
            Smtp = new SmtpSettingsDto
            {
                Host = dto.Smtp.Host,
                Port = dto.Smtp.Port,
                UseSsl = dto.Smtp.UseSsl,
                Username = dto.Smtp.Username,
                Password = Unprotect(dto.Smtp.Password)
            },
            SendGrid = new SendGridSettingsDto { ApiKey = Unprotect(dto.SendGrid.ApiKey) }
        };
    }

    private string Protect(string value) => string.IsNullOrEmpty(value) ? value : _protector.Protect(value);

    private string Unprotect(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        try
        {
            return _protector.Unprotect(value);
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            _logger.LogWarning(ex, "Failed to decrypt a stored Parameters secret for group '{GroupKey}'; treating it as unset. This can happen after a Data Protection key ring change; re-saving the Parameters page will re-encrypt under the current key ring.", EmailSettingsGroupKey);
            return string.Empty;
        }
    }
}
