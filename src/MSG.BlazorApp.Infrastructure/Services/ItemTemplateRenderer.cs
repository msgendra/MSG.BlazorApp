using System.Globalization;
using System.Text.Encodings.Web;
using Fluid;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ItemTemplateRenderer : IItemTemplateRenderer
{
    private readonly FluidParser _parser;
    private readonly TemplateOptions _templateOptions;
    private readonly IFileProvider _fileProvider;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public ItemTemplateRenderer(IOptions<ItemTemplateSettings> settings, IStringLocalizer<SharedResource> localizer)
    {
        _localizer = localizer;

        var templatesPath = Path.IsPathRooted(settings.Value.TemplatesPath)
            ? settings.Value.TemplatesPath
            : Path.Combine(AppContext.BaseDirectory, settings.Value.TemplatesPath);

        Directory.CreateDirectory(templatesPath);

        _parser = new FluidParser();
        _fileProvider = new PhysicalFileProvider(templatesPath);
        _templateOptions = new TemplateOptions { FileProvider = _fileProvider };
        _templateOptions.MemberAccessStrategy.IgnoreCasing = true;

        // The anonymous types built in RenderAsync never vary in shape between calls, and C#
        // unifies structurally identical anonymous types into one compiler-generated type per
        // assembly -- so registering throwaway samples of the same shape here registers the
        // exact same runtime Type. This service is a singleton, so doing it once at construction
        // avoids repeating the registration on every public page request.
        var sampleLabels = new { category = string.Empty, price = string.Empty };
        var sampleItemModel = new
        {
            name = string.Empty,
            description = string.Empty,
            price = string.Empty,
            currency_iso = string.Empty,
            category_name = string.Empty,
            cover_image_url = string.Empty,
            labels = sampleLabels
        };
        _templateOptions.MemberAccessStrategy.Register(sampleItemModel.GetType());
        _templateOptions.MemberAccessStrategy.Register(sampleLabels.GetType());
    }

    public async Task<string> RenderAsync(string templateId, ItemDto item, CancellationToken ct = default)
    {
        var fileName = $"{templateId}.liquid";
        var fileInfo = _fileProvider.GetFileInfo(fileName);
        if (!fileInfo.Exists)
            throw new FileNotFoundException($"Item template '{fileName}' not found.");

        string source;
        using (var stream = fileInfo.CreateReadStream())
        using (var reader = new StreamReader(stream))
            source = await reader.ReadToEndAsync(ct);

        if (!_parser.TryParse(source, out var template, out var error))
            throw new InvalidOperationException($"Failed to parse item template '{fileName}': {error}");

        // Item has no per-entity Language the way Post does, so labels resolve against the
        // ambient request culture (CultureInfo.CurrentUICulture) rather than swapping to a
        // per-item culture -- there's nothing else to swap to here.
        var labels = new
        {
            category = (string)_localizer["Items.FieldCategory"],
            price = (string)_localizer["Items.FieldPrice"]
        };

        var itemModel = new
        {
            name = item.Name,
            description = item.Description ?? string.Empty,
            // F2 formatted with InvariantCulture so the pre-formatted decimal string is
            // deterministic regardless of the host machine/server's OS locale (e.g. an
            // es-AR host would otherwise render "19,99" instead of "19.99") -- this is a
            // numeric-formatting fix only, not a per-item culture swap for labels.
            price = item.Price.ToString("F2", CultureInfo.InvariantCulture),
            currency_iso = item.CurrencyISO,
            category_name = item.CategoryName,
            cover_image_url = item.CoverImageUrl ?? string.Empty,
            labels
        };

        var model = new { item = itemModel };

        var context = new TemplateContext(model, _templateOptions);
        var writer = new StringWriter();
        await template.RenderAsync(writer, HtmlEncoder.Default, context);
        return writer.ToString();
    }
}
