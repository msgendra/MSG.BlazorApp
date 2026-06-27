using System.Text.Encodings.Web;
using Fluid;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Models.Email;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Email;

public class FluidEmailTemplateService : IEmailTemplateService
{
    private readonly FluidParser _parser;
    private readonly TemplateOptions _templateOptions;

    public FluidEmailTemplateService(IOptions<EmailSettings> emailSettings)
    {
        var settings = emailSettings.Value;
        var templatesPath = Path.IsPathRooted(settings.TemplatesPath)
            ? settings.TemplatesPath
            : Path.Combine(AppContext.BaseDirectory, settings.TemplatesPath);

        _parser = new FluidParser();
        _templateOptions = new TemplateOptions
        {
            FileProvider = new PhysicalFileProvider(templatesPath),
        };
        _templateOptions.MemberAccessStrategy.IgnoreCasing = true;

        _templateOptions.MemberAccessStrategy.Register<WelcomeEmailModel>();
        _templateOptions.MemberAccessStrategy.Register<PasswordResetEmailModel>();
        _templateOptions.MemberAccessStrategy.Register<EmailConfirmationEmailModel>();
        _templateOptions.MemberAccessStrategy.Register<GenericEmailModel>();
    }

    public async Task<string> RenderAsync(string templateName, object model, string culture = "es")
    {
        var fileInfo = GetFileInfo(templateName, culture);

        string source;
        using (var stream = fileInfo.CreateReadStream())
        using (var reader = new StreamReader(stream))
            source = await reader.ReadToEndAsync();

        if (!_parser.TryParse(source, out var template, out var error))
            throw new InvalidOperationException($"Failed to parse template '{templateName}.{culture}.liquid': {error}");

        var context = new TemplateContext(model, _templateOptions);
        var writer = new StringWriter();
        await template.RenderAsync(writer, HtmlEncoder.Default, context);
        return writer.ToString();
    }

    private IFileInfo GetFileInfo(string templateName, string culture)
    {
        var fileName = $"{templateName}.{culture}.liquid";
        var fileInfo = _templateOptions.FileProvider.GetFileInfo(fileName);
        if (fileInfo.Exists)
            return fileInfo;

        var fallback = $"{templateName}.es.liquid";
        fileInfo = _templateOptions.FileProvider.GetFileInfo(fallback);
        if (fileInfo.Exists)
            return fileInfo;

        throw new FileNotFoundException($"Email template '{templateName}.{culture}.liquid' not found and no 'es' fallback exists.");
    }
}
