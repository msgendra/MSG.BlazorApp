using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IParameterService
{
    Task<ServiceResult<EmailSettingsDto>> GetEmailSettingsAsync(CancellationToken ct = default);
    Task<ServiceResult> UpdateEmailSettingsAsync(EmailSettingsDto dto, CancellationToken ct = default);
}
