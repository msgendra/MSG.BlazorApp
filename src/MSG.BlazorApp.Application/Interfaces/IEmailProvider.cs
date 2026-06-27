namespace MSG.BlazorApp.Application.Interfaces;

public interface IEmailProvider
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
}
