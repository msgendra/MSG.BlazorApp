namespace MSG.BlazorApp.Application.Models.Email;

public record PasswordResetEmailModel(string DisplayName, string ResetLink, int ExpiryMinutes, string AppName);
