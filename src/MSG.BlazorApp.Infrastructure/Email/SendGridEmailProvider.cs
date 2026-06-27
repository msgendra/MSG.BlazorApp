using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Settings;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace MSG.BlazorApp.Infrastructure.Email;

public class SendGridEmailProvider : IEmailProvider
{
    private readonly ISendGridClient _client;
    private readonly IOptions<EmailSettings> _emailSettings;
    private readonly ILogger<SendGridEmailProvider> _logger;

    public SendGridEmailProvider(ISendGridClient client, IOptions<EmailSettings> emailSettings, ILogger<SendGridEmailProvider> logger)
    {
        _client = client;
        _emailSettings = emailSettings;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var settings = _emailSettings.Value;

        var msg = new SendGridMessage
        {
            From = new EmailAddress(settings.FromAddress, settings.FromName),
            Subject = subject,
            HtmlContent = htmlBody,
            PlainTextContent = EmailHtmlHelper.StripHtmlTags(htmlBody),
        };
        msg.AddTo(new EmailAddress(to));

        var response = await _client.SendEmailAsync(msg, ct).ConfigureAwait(false);

        if ((int)response.StatusCode >= 400)
        {
            var body = await response.Body.ReadAsStringAsync(ct).ConfigureAwait(false);
            _logger.LogError("SendGrid error {StatusCode} sending to {To}: {Body}", (int)response.StatusCode, to, body);
            throw new InvalidOperationException(
                $"SendGrid returned {(int)response.StatusCode}: {body}");
        }
    }
}
