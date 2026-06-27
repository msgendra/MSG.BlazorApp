namespace MSG.BlazorApp.Application.Interfaces;

public interface IEmailJobService
{
    void EnqueueWelcomeEmail(string to, string displayName, string culture, string setPasswordUrl);
    void EnqueuePasswordResetEmail(string to, string displayName, string resetLink, string culture);
    void EnqueueEmailConfirmationEmail(string to, string displayName, string confirmLink, string culture);
    void EnqueueGenericEmail(string to, string subject, string title, string body, string culture);
}
