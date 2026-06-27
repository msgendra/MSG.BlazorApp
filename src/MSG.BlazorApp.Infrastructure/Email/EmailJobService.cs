using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Email;

public class EmailJobService : IEmailJobService
{
    private readonly IBackgroundJobService _jobs;

    public EmailJobService(IBackgroundJobService jobs)
    {
        _jobs = jobs;
    }

    public void EnqueueWelcomeEmail(string to, string displayName, string culture, string setPasswordUrl)
        => _jobs.Enqueue<EmailSendJob>(x => x.SendWelcomeEmailAsync(to, displayName, culture, setPasswordUrl, CancellationToken.None));

    public void EnqueuePasswordResetEmail(string to, string displayName, string resetLink, string culture)
        => _jobs.Enqueue<EmailSendJob>(x => x.SendPasswordResetEmailAsync(to, displayName, resetLink, culture, CancellationToken.None));

    public void EnqueueEmailConfirmationEmail(string to, string displayName, string confirmLink, string culture)
        => _jobs.Enqueue<EmailSendJob>(x => x.SendEmailConfirmationEmailAsync(to, displayName, confirmLink, culture, CancellationToken.None));

    public void EnqueueGenericEmail(string to, string subject, string title, string body, string culture)
        => _jobs.Enqueue<EmailSendJob>(x => x.SendGenericEmailAsync(to, subject, title, body, culture, CancellationToken.None));
}
