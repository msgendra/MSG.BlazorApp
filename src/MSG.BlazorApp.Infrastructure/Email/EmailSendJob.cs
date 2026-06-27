using Hangfire;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Models.Email;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Email;

public class EmailSendJob
{
    private readonly IEmailProvider _provider;
    private readonly IEmailTemplateService _templates;
    private readonly IOptions<EmailSettings> _emailSettings;
    private readonly ILogger<EmailSendJob> _logger;

    private static readonly Dictionary<string, string> WelcomeSubjects = new()
    {
        ["es"] = "Bienvenido",
        ["en-US"] = "Welcome",
    };

    private static readonly Dictionary<string, string> PasswordResetSubjects = new()
    {
        ["es"] = "Restablecer contraseña",
        ["en-US"] = "Reset your password",
    };

    private static readonly Dictionary<string, string> EmailConfirmationSubjects = new()
    {
        ["es"] = "Confirma tu correo electrónico",
        ["en-US"] = "Confirm your email",
    };

    public EmailSendJob(
        IEmailProvider provider,
        IEmailTemplateService templates,
        IOptions<EmailSettings> emailSettings,
        ILogger<EmailSendJob> logger)
    {
        _provider = provider;
        _templates = templates;
        _emailSettings = emailSettings;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendWelcomeEmailAsync(string to, string displayName, string culture, CancellationToken ct)
    {
        var loginUrl = $"{_emailSettings.Value.AppBaseUrl}/login";
        var model = new WelcomeEmailModel(displayName, "MSG Admin", loginUrl);
        var html = await _templates.RenderAsync("welcome", model, culture);
        var subject = WelcomeSubjects.GetValueOrDefault(culture, WelcomeSubjects["es"]);
        await _provider.SendAsync(to, subject, html, ct);
        _logger.LogInformation("Welcome email sent to {To}", to);
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendPasswordResetEmailAsync(string to, string displayName, string resetLink, string culture, CancellationToken ct)
    {
        var model = new PasswordResetEmailModel(displayName, resetLink, 60, "MSG Admin");
        var html = await _templates.RenderAsync("password-reset", model, culture);
        var subject = PasswordResetSubjects.GetValueOrDefault(culture, PasswordResetSubjects["es"]);
        await _provider.SendAsync(to, subject, html, ct);
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendEmailConfirmationEmailAsync(string to, string displayName, string confirmLink, string culture, CancellationToken ct)
    {
        var model = new EmailConfirmationEmailModel(displayName, confirmLink, "MSG Admin");
        var html = await _templates.RenderAsync("email-confirmation", model, culture);
        var subject = EmailConfirmationSubjects.GetValueOrDefault(culture, EmailConfirmationSubjects["es"]);
        await _provider.SendAsync(to, subject, html, ct);
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendGenericEmailAsync(string to, string subject, string title, string body, string culture, CancellationToken ct)
    {
        var model = new GenericEmailModel(title, body, "MSG Admin");
        var html = await _templates.RenderAsync("generic", model, culture);
        await _provider.SendAsync(to, subject, html, ct);
    }
}
