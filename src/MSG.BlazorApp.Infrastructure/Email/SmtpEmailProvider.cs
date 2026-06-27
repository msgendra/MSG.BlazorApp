using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Email;

public class SmtpEmailProvider : IEmailProvider
{
    private readonly IOptions<EmailSettings> _emailSettings;
    private readonly IOptions<SmtpSettings> _smtpSettings;

    public SmtpEmailProvider(IOptions<EmailSettings> emailSettings, IOptions<SmtpSettings> smtpSettings)
    {
        _emailSettings = emailSettings;
        _smtpSettings = smtpSettings;
    }

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var settings = _emailSettings.Value;
        var smtp = _smtpSettings.Value;

        var builder = new BodyBuilder
        {
            HtmlBody = htmlBody,
            TextBody = EmailHtmlHelper.StripHtmlTags(htmlBody),
        };

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = builder.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(
            smtp.Host,
            smtp.Port,
            smtp.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls,
            ct);
        if (!string.IsNullOrEmpty(smtp.Username) && !string.IsNullOrEmpty(smtp.Password))
            await client.AuthenticateAsync(smtp.Username, smtp.Password, ct);
        await client.SendAsync(message, ct);
        await client.DisconnectAsync(quit: true, ct);
    }
}
