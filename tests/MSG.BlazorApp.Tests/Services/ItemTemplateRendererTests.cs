using FluentAssertions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class ItemTemplateRendererTests : IDisposable
{
    private readonly string _tempDir;
    private readonly Mock<IStringLocalizer<SharedResource>> _localizer = new();

    public ItemTemplateRendererTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDir);

        _localizer.Setup(l => l["Items.FieldCategory"]).Returns(new LocalizedString("Items.FieldCategory", "Category"));
        _localizer.Setup(l => l["Items.FieldPrice"]).Returns(new LocalizedString("Items.FieldPrice", "Price"));
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private ItemTemplateRenderer CreateSut() =>
        new(Options.Create(new ItemTemplateSettings { TemplatesPath = _tempDir }), _localizer.Object);

    private static ItemDto MakeItem() => new()
    {
        Id = 1,
        Name = "Wireless Mouse",
        Description = "A mouse with no wires.",
        CurrencyISO = "USD",
        Price = 19.99m,
        CategoryName = "Electronics",
        CoverImageUrl = "/uploads/Items/cover.jpg"
    };

    [Fact]
    public async Task RenderAsync_RendersNameAndPrice()
    {
        File.WriteAllText(Path.Combine(_tempDir, "item-card.liquid"),
            "<h2>{{ item.name }}</h2><span>{{ item.currency_iso }} {{ item.price }}</span>");

        var result = await CreateSut().RenderAsync("item-card", MakeItem(), CancellationToken.None);

        result.Should().Contain("Wireless Mouse");
        result.Should().Contain("USD 19.99");
    }

    [Fact]
    public async Task RenderAsync_RendersLabelsFromLocalizer()
    {
        File.WriteAllText(Path.Combine(_tempDir, "item-detail.liquid"),
            "{{ item.labels.category }}: {{ item.category_name }} | {{ item.labels.price }}: {{ item.price }}");

        var result = await CreateSut().RenderAsync("item-detail", MakeItem(), CancellationToken.None);

        result.Should().Be("Category: Electronics | Price: 19.99");
    }

    [Fact]
    public async Task RenderAsync_RendersDescriptionAndCoverImage()
    {
        File.WriteAllText(Path.Combine(_tempDir, "item-detail.liquid"),
            "<p>{{ item.description }}</p><img src=\"{{ item.cover_image_url }}\" />");

        var result = await CreateSut().RenderAsync("item-detail", MakeItem(), CancellationToken.None);

        result.Should().Contain("A mouse with no wires.");
        result.Should().Contain("/uploads/Items/cover.jpg");
    }

    [Fact]
    public async Task RenderAsync_TemplateNotFound_Throws()
    {
        var act = async () => await CreateSut().RenderAsync("nonexistent", MakeItem(), CancellationToken.None);

        await act.Should().ThrowAsync<FileNotFoundException>();
    }
}
