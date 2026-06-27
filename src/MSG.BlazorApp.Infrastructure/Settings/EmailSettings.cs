namespace MSG.BlazorApp.Infrastructure.Settings;

public class EmailSettings
{
    public string Provider { get; set; } = "Smtp";
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;
    public string TemplatesPath { get; set; } = "Templates";
    public string AppBaseUrl { get; set; } = string.Empty;
}
