using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Infrastructure.Email;

public class SmtpEmailProvider : IEmailSender
{
    public async Task SendAsync(EmailSettingsDto settings, string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var smtp = settings.Smtp;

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
