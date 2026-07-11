using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Infrastructure.Email;

public class EmailProviderRouter : IEmailProvider
{
    private readonly IParameterService _parameterService;
    private readonly IEmailSender _smtpSender;
    private readonly IEmailSender _sendGridSender;

    public EmailProviderRouter(
        IParameterService parameterService,
        IEmailSender smtpSender,
        IEmailSender sendGridSender)
    {
        _parameterService = parameterService;
        _smtpSender = smtpSender;
        _sendGridSender = sendGridSender;
    }

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var result = await _parameterService.GetEmailSettingsAsync(ct);
        var settings = result.Success && result.Data is not null ? result.Data : new EmailSettingsDto();

        if (!string.IsNullOrWhiteSpace(settings.SendGrid.ApiKey))
            await _sendGridSender.SendAsync(settings, to, subject, htmlBody, ct);
        else
            await _smtpSender.SendAsync(settings, to, subject, htmlBody, ct);
    }
}
