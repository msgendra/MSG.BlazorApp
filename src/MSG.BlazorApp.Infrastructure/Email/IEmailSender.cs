using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Infrastructure.Email;

public interface IEmailSender
{
    Task SendAsync(EmailSettingsDto settings, string to, string subject, string htmlBody, CancellationToken ct = default);
}
