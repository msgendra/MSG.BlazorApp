namespace MSG.BlazorApp.Infrastructure.Settings;

public class EmailSettings
{
    public string TemplatesPath { get; set; } = "Templates/Email";
    public string AppBaseUrl { get; set; } = string.Empty;
}
