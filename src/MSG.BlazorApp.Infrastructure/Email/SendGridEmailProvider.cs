using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Contracts.Parameters;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace MSG.BlazorApp.Infrastructure.Email;

public class SendGridEmailProvider : IEmailSender
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SendGridEmailProvider> _logger;

    public SendGridEmailProvider(IHttpClientFactory httpClientFactory, ILogger<SendGridEmailProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task SendAsync(EmailSettingsDto settings, string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var httpClient = _httpClientFactory.CreateClient("SendGrid");
        var client = new SendGridClient(httpClient, settings.SendGrid.ApiKey);

        var msg = new SendGridMessage
        {
            From = new EmailAddress(settings.FromAddress, settings.FromName),
            Subject = subject,
            HtmlContent = htmlBody,
            PlainTextContent = EmailHtmlHelper.StripHtmlTags(htmlBody),
        };
        msg.AddTo(new EmailAddress(to));

        var response = await client.SendEmailAsync(msg, ct).ConfigureAwait(false);

        if ((int)response.StatusCode >= 400)
        {
            var body = await response.Body.ReadAsStringAsync(ct).ConfigureAwait(false);
            _logger.LogError("SendGrid error {StatusCode} sending to {To}: {Body}", (int)response.StatusCode, to, body);
            throw new InvalidOperationException($"SendGrid returned {(int)response.StatusCode}: {body}");
        }
    }
}
