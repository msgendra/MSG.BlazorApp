namespace MSG.BlazorApp.Application.Interfaces;

public interface IEmailTemplateService
{
    Task<string> RenderAsync(string templateName, object model, string culture = "es");
}
