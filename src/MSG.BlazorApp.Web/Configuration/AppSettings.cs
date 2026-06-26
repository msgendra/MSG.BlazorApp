namespace MSG.BlazorApp.Web.Configuration;

public class AppSettings
{
    public const string SectionName = "App";

    public string Name { get; init; } = "MSG Admin";
    public string Version { get; init; } = "1.0.0";
}
