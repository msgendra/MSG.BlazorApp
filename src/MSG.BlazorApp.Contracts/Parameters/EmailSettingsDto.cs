using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Parameters;

public class EmailSettingsDto
{
    [Display(Name = "Parameters.FromAddress")]
    public string FromAddress { get; set; } = string.Empty;

    [Display(Name = "Parameters.FromName")]
    public string FromName { get; set; } = string.Empty;

    public SmtpSettingsDto Smtp { get; set; } = new();

    public SendGridSettingsDto SendGrid { get; set; } = new();
}

public class SmtpSettingsDto
{
    [Display(Name = "Parameters.SmtpHost")]
    public string Host { get; set; } = string.Empty;

    [Display(Name = "Parameters.SmtpPort")]
    public int Port { get; set; } = 587;

    public bool UseSsl { get; set; } = true;

    [Display(Name = "Parameters.SmtpUsername")]
    public string Username { get; set; } = string.Empty;

    [Display(Name = "Parameters.SmtpPassword")]
    public string Password { get; set; } = string.Empty;
}

public class SendGridSettingsDto
{
    [Display(Name = "Parameters.SendGridApiKey")]
    public string ApiKey { get; set; } = string.Empty;
}
