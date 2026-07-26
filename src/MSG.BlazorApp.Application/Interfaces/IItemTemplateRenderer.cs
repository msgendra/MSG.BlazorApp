using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IItemTemplateRenderer
{
    Task<string> RenderAsync(string templateId, ItemDto item, CancellationToken ct = default);
}
