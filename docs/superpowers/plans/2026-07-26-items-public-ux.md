# Items Public UX Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a category filter to the public `/items` list and redesign the `item-card.liquid`/`item-detail.liquid` Liquid templates into a responsive, polished layout.

**Architecture:** Additive changes only, no new render modes or architectural shifts. A new `CategoryId` filter flows through `PagedItemRequest` → `ItemService.GetPagedAsync`; `PublicItemList` renders a chip-row filter as plain links (query-string navigation, matching the page's static-SSR/no-`@rendermode` nature); the two Liquid templates get restyled markup backed by a new, theme-aware stylesheet linked only on the public Items pages.

**Tech Stack:** .NET 10, Blazor Server (static SSR for these pages), MudBlazor 9.7.0, EF Core (PostgreSQL/InMemory for tests), Fluid (Liquid templating), xUnit + FluentAssertions + Moq.

## Global Constraints

- No bUnit/component tests in this codebase — Razor pages are verified by build + manual browser check only (per `.claude/memory/feedback_test_after_feature.md`).
- After every task that changes product code: build (`dotnet build MSG.BlazorApp.slnx`) and run tests (`dotnet test MSG.BlazorApp.slnx`) before moving on.
- All user-facing strings go in `SharedResource.resx` / `SharedResource.en-US.resx` (`Items.*` namespace) — never hardcode UI copy.
- CSS must reference MudBlazor's CSS custom properties (`--mud-palette-*`, `--mud-elevation-*`, `--mud-default-borderradius`) rather than hardcoded colors, confirmed against MudBlazor 9.7.0's actual generated variable names: `--mud-palette-primary`, `--mud-palette-primary-text`, `--mud-palette-text-primary`, `--mud-palette-text-secondary`, `--mud-palette-surface`, `--mud-palette-lines-default`, `--mud-palette-background`, `--mud-elevation-1`..`--mud-elevation-24`, `--mud-default-borderradius`.
- These public Items pages have no `@rendermode` directive (static SSR) — any new interactive control must use plain `<a href>` navigation, never `@onclick`.
- Spec: `docs/superpowers/specs/2026-07-26-items-public-ux-design.md`.

---

### Task 1: Category filter — data layer

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Items/PagedItemRequest.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs` (in `GetPagedAsync`, right after the existing `ActiveOnly` filter block, currently around line 51-54)
- Test: `tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs`

**Interfaces:**
- Produces: `PagedItemRequest.CategoryId` (`int?`, default `null`) — consumed by `ItemService.GetPagedAsync` and, in Task 2, by `PublicItemList`.

- [ ] **Step 1: Add the `CategoryId` property**

```csharp
// src/MSG.BlazorApp.Contracts/Items/PagedItemRequest.cs
namespace MSG.BlazorApp.Contracts.Items;

public class PagedItemRequest
{
    public int Page { get; set; }
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
    public bool ActiveOnly { get; set; }
    public int? CategoryId { get; set; }
}
```

- [ ] **Step 2: Write the failing test**

Add to `tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs` (this class already seeds one category into `_categoryId` in its constructor via `SeedReferencesAsync`; this test adds a second category):

```csharp
[Fact]
public async Task GetPagedAsync_FiltersByCategoryId()
{
    var otherCategory = new ItemCategory { Name = "Other Category" };
    _db.ItemCategories.Add(otherCategory);
    await _db.SaveChangesAsync();

    await SeedItemAsync(
        MakeItem("In Target Category"),
        new Item { Name = "In Other Category", CurrencyId = _currencyId, CategoryId = otherCategory.Id, Price = 9.99m });

    var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 25, CategoryId = _categoryId });

    result.Success.Should().BeTrue();
    result.Data!.Items.Should().HaveCount(1);
    result.Data.Items.Should().ContainSingle(x => x.Name == "In Target Category");
}
```

- [ ] **Step 3: Run the test and confirm it fails**

Run: `dotnet test MSG.BlazorApp.slnx --filter GetPagedAsync_FiltersByCategoryId`
Expected: FAIL — both items are returned because `CategoryId` isn't applied yet.

- [ ] **Step 4: Implement the filter**

In `src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs`, immediately after the existing block:

```csharp
if (request.ActiveOnly)
{
    query = query.Where(x => x.IsActive && x.Category.IsActive);
}
```

add:

```csharp
if (request.CategoryId.HasValue)
{
    query = query.Where(x => x.CategoryId == request.CategoryId.Value);
}
```

- [ ] **Step 5: Run the test and confirm it passes**

Run: `dotnet test MSG.BlazorApp.slnx --filter GetPagedAsync_FiltersByCategoryId`
Expected: PASS

- [ ] **Step 6: Run the full test suite (regression check)**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: all tests pass, including the existing `ItemServiceTests` cases.

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Items/PagedItemRequest.cs src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs
git commit -m "feat: add CategoryId filter to PagedItemRequest and ItemService.GetPagedAsync"
```

---

### Task 2: Category filter — public list UI

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor`

**Interfaces:**
- Consumes: `PagedItemRequest.CategoryId` (Task 1), `IItemCategoryService.GetAllAsync()` (existing — returns `ServiceResult<IReadOnlyList<ItemCategoryDto>>`, `ItemCategoryDto` has `Id`, `Name`, `IsActive`).
- Produces: `PublicItemList._categories` (`IReadOnlyList<ItemCategoryDto>`), `PublicItemList._categoryId` (`int?`), `PublicItemList.PageHref(int page)` (`string`) — used by the pagination buttons in the same file.

- [ ] **Step 1: Add the localization key (both cultures)**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, immediately after the `Items.PublicListEmpty` entry (around line 1712):

```xml
<data name="Items.PublicCategoryAll" xml:space="preserve">
  <value>Todos</value>
</data>
```

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, at the same relative position:

```xml
<data name="Items.PublicCategoryAll" xml:space="preserve">
  <value>All</value>
</data>
```

- [ ] **Step 2: Wire the category filter into the code-behind**

Replace the full contents of `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor.cs` with:

```csharp
using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Items;

public partial class PublicItemList
{
    private const int PageSize = 12;

    [Inject] private IItemService ItemService { get; set; } = default!;
    [Inject] private IItemCategoryService ItemCategoryService { get; set; } = default!;
    [Inject] private IItemTemplateRenderer TemplateRenderer { get; set; } = default!;

    [SupplyParameterFromQuery(Name = "page")] private string? PageRaw { get; set; }
    [SupplyParameterFromQuery(Name = "category")] private string? CategoryRaw { get; set; }

    private PagedResultView? _result;
    private Dictionary<int, string> _renderedCards = [];
    private IReadOnlyList<ItemCategoryDto> _categories = [];
    private int? _categoryId;

    private bool HasPrevious => _result is not null && _result.Page > 0;
    private bool HasNext => _result is not null && (_result.Page + 1) * _result.PageSize < _result.TotalCount;

    protected override async Task OnInitializedAsync()
    {
        var page = int.TryParse(PageRaw, out var parsedPage) && parsedPage >= 0 ? parsedPage : 0;
        _categoryId = int.TryParse(CategoryRaw, out var parsedCategory) && parsedCategory > 0 ? parsedCategory : null;

        var categoriesResult = await ItemCategoryService.GetAllAsync();
        _categories = categoriesResult.Success
            ? categoriesResult.Data!.Where(c => c.IsActive).ToList()
            : [];

        var result = await ItemService.GetPagedAsync(new PagedItemRequest
        {
            Page = page,
            PageSize = PageSize,
            ActiveOnly = true,
            CategoryId = _categoryId
        });

        var items = result.Success ? result.Data!.Items : [];

        _renderedCards = [];
        foreach (var item in items)
        {
            _renderedCards[item.Id] = await TemplateRenderer.RenderAsync("item-card", item);
        }

        _result = new PagedResultView
        {
            Items = items,
            Page = page,
            PageSize = PageSize,
            TotalCount = result.Success ? result.Data!.TotalCount : 0
        };
    }

    private string PageHref(int page) =>
        _categoryId.HasValue ? $"/items?page={page}&category={_categoryId}" : $"/items?page={page}";

    private sealed class PagedResultView
    {
        public IReadOnlyList<ItemDto> Items { get; init; } = [];
        public int Page { get; init; }
        public int PageSize { get; init; }
        public int TotalCount { get; init; }
    }
}
```

- [ ] **Step 3: Add the chip row and fix pagination links in the markup**

Replace the full contents of `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor` with:

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor *@
@page "/items"
@layout PublicLayout
@inject IStringLocalizer<SharedResource> L

<HeadContent>
    <link rel="stylesheet" href="/css/items-public.css" />
</HeadContent>

<AppPageTitle Title="@L["Items.PublicListTitle"]" />

<MudText Typo="Typo.h3" Class="mb-6">@L["Items.PublicListTitle"]</MudText>

@if (_categories.Count > 0)
{
    <div class="item-category-filter mb-6">
        <a class="item-category-chip @(_categoryId is null ? "item-category-chip--active" : "")" href="/items">
            @L["Items.PublicCategoryAll"]
        </a>
        @foreach (var category in _categories)
        {
            <a class="item-category-chip @(_categoryId == category.Id ? "item-category-chip--active" : "")"
               href="@($"/items?category={category.Id}")">
                @category.Name
            </a>
        }
    </div>
}

@if (_result is null || _result.Items.Count == 0)
{
    <MudText Typo="Typo.body1">@L["Items.PublicListEmpty"]</MudText>
}
else
{
    <MudGrid>
        @foreach (var item in _result.Items)
        {
            <MudItem xs="12" sm="6" md="4">
                <MudLink Href="@($"/items/{item.Id}")" Underline="Underline.None" Color="Color.Inherit">
                    @((MarkupString)_renderedCards[item.Id])
                </MudLink>
            </MudItem>
        }
    </MudGrid>

    <div class="d-flex justify-space-between align-center mt-6">
        @if (HasPrevious)
        {
            <MudButton Variant="Variant.Outlined" Href="@PageHref(_result!.Page - 1)">@L["Items.PublicPrevious"]</MudButton>
        }
        else
        {
            <span></span>
        }
        @if (HasNext)
        {
            <MudButton Variant="Variant.Outlined" Href="@PageHref(_result!.Page + 1)">@L["Items.PublicNext"]</MudButton>
        }
    </div>
}
```

Note: the `<link>` in `<HeadContent>` points at `/css/items-public.css`, created in Task 3. The page will build and run fine before Task 3 lands (a 404 on the stylesheet doesn't break the page), but hold off manually verifying the visual result until Task 3 is done.

- [ ] **Step 4: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: builds with no errors (this task has no new automated tests — Razor pages are verified by build + manual check per this codebase's convention).

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor.cs src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor
git commit -m "feat: add category filter chip row to public Items list"
```

---

### Task 3: Template redesign + stylesheet

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Templates/Items/item-card.liquid`
- Modify: `src/MSG.BlazorApp.Infrastructure/Templates/Items/item-detail.liquid`
- Create: `src/MSG.BlazorApp.Web/wwwroot/css/items-public.css`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor` (add the same `<HeadContent>` stylesheet link Task 2 added to the list page)

**Interfaces:**
- Consumes: the `item.*` Liquid model fields already produced by `ItemTemplateRenderer.RenderAsync` (`item.name`, `item.description`, `item.price`, `item.currency_iso`, `item.category_name`, `item.cover_image_url`, `item.labels.category`, `item.labels.price`) — unchanged, no C# renderer changes in this task.
- Produces: CSS classes `item-category-filter`, `item-category-chip`, `item-category-chip--active` (consumed by Task 2's markup, already written), plus `item-card__*` and `item-detail__*` classes consumed by the two Liquid templates below.

- [ ] **Step 1: Redesign `item-card.liquid`**

```liquid
{% comment %} src/MSG.BlazorApp.Infrastructure/Templates/Items/item-card.liquid {% endcomment %}
<article class="item-card">
	<div class="item-card__image">
		{% if item.cover_image_url != "" %}
		<img src="{{ item.cover_image_url }}" alt="{{ item.name }}" loading="lazy" decoding="async" />
		{% endif %}
	</div>
	<div class="item-card__body">
		<span class="item-card__category">{{ item.category_name }}</span>
		<h3 class="item-card__name">{{ item.name }}</h3>
		<div class="item-card__price">{{ item.currency_iso }} {{ item.price }}</div>
	</div>
</article>
```

- [ ] **Step 2: Redesign `item-detail.liquid`**

```liquid
{% comment %} src/MSG.BlazorApp.Infrastructure/Templates/Items/item-detail.liquid {% endcomment %}
<article class="item-detail">
	<span class="item-detail__category">{{ item.category_name }}</span>
	<h1 class="item-detail__name">{{ item.name }}</h1>
	<div class="item-detail__price">{{ item.currency_iso }} {{ item.price }}</div>
	{% if item.cover_image_url != "" %}
	<img class="item-detail__cover-fallback" src="{{ item.cover_image_url }}" alt="{{ item.name }}" loading="lazy" decoding="async" />
	{% endif %}
	<div class="item-detail__description">{{ item.description }}</div>
</article>
```

- [ ] **Step 3: Create the stylesheet**

```css
/* src/MSG.BlazorApp.Web/wwwroot/css/items-public.css */

.item-category-filter {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;
    overflow-x: auto;
    padding-bottom: 0.25rem;
}

.item-category-chip {
    display: inline-flex;
    align-items: center;
    padding: 0.4rem 1rem;
    border-radius: 999px;
    border: 1px solid var(--mud-palette-lines-default);
    color: var(--mud-palette-text-primary);
    text-decoration: none;
    font-size: 0.875rem;
    white-space: nowrap;
    transition: background-color 0.15s ease, color 0.15s ease, border-color 0.15s ease;
}

.item-category-chip:hover {
    background-color: var(--mud-palette-background);
    border-color: var(--mud-palette-primary);
}

.item-category-chip--active {
    background-color: var(--mud-palette-primary);
    border-color: var(--mud-palette-primary);
    color: var(--mud-palette-primary-text);
}

.item-card {
    display: flex;
    flex-direction: column;
    height: 100%;
    border-radius: var(--mud-default-borderradius);
    overflow: hidden;
    background-color: var(--mud-palette-surface);
    box-shadow: var(--mud-elevation-1);
    transition: box-shadow 0.2s ease, transform 0.2s ease;
}

.item-card:hover {
    box-shadow: var(--mud-elevation-4);
    transform: translateY(-2px);
}

.item-card__image {
    position: relative;
    width: 100%;
    aspect-ratio: 4 / 3;
    background-color: var(--mud-palette-background);
    overflow: hidden;
}

.item-card__image img {
    width: 100%;
    height: 100%;
    object-fit: cover;
    display: block;
}

.item-card__body {
    display: flex;
    flex-direction: column;
    gap: 0.35rem;
    padding: 1rem;
}

.item-card__category {
    align-self: flex-start;
    font-size: 0.75rem;
    font-weight: 600;
    text-transform: uppercase;
    letter-spacing: 0.03em;
    color: var(--mud-palette-text-secondary);
}

.item-card__name {
    margin: 0;
    font-size: 1rem;
    font-weight: 600;
    color: var(--mud-palette-text-primary);
    display: -webkit-box;
    -webkit-line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
    min-height: 2.6em;
}

.item-card__price {
    margin-top: auto;
    font-size: 1.125rem;
    font-weight: 700;
    color: var(--mud-palette-primary);
}

.item-detail {
    max-width: 70ch;
    margin: 0 auto;
}

.item-detail__category {
    display: inline-block;
    margin-bottom: 0.5rem;
    padding: 0.25rem 0.75rem;
    border-radius: 999px;
    background-color: var(--mud-palette-background);
    color: var(--mud-palette-text-secondary);
    font-size: 0.75rem;
    font-weight: 600;
    text-transform: uppercase;
    letter-spacing: 0.03em;
}

.item-detail__name {
    margin: 0 0 0.5rem;
    font-size: 1.75rem;
    font-weight: 700;
    color: var(--mud-palette-text-primary);
}

.item-detail__price {
    margin-bottom: 1.5rem;
    font-size: 1.5rem;
    font-weight: 700;
    color: var(--mud-palette-primary);
}

.item-detail__cover-fallback {
    width: 100%;
    max-height: 420px;
    object-fit: cover;
    border-radius: var(--mud-default-borderradius);
    margin-bottom: 1.5rem;
}

.item-detail__description {
    color: var(--mud-palette-text-primary);
    line-height: 1.7;
    white-space: pre-line;
}

@media (max-width: 600px) {
    .item-detail__name {
        font-size: 1.375rem;
    }

    .item-detail__price {
        font-size: 1.25rem;
    }
}
```

- [ ] **Step 4: Link the stylesheet on the detail page**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor`, add a `<HeadContent>` block right after the existing `@inject` line (mirroring what Task 2 added to `PublicItemList.razor`):

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor *@
@page "/items/{Id:int}"
@layout PublicLayout
@inject IStringLocalizer<SharedResource> L

<HeadContent>
    <link rel="stylesheet" href="/css/items-public.css" />
</HeadContent>

@if (_notFound)
{
    <AppPageTitle Title="@L["Items.PublicNotFoundTitle"]" />
    <MudText Typo="Typo.h4" Class="mb-2">@L["Items.PublicNotFoundTitle"]</MudText>
    <MudText Typo="Typo.body1">@L["Items.PublicNotFoundMessage"]</MudText>
}
else if (_item is not null)
{
    <AppPageTitle Title="@_item.Name" />
    @if (GalleryImageUrls.Count > 0)
    {
        <ItemGalleryCarousel ImageUrls="GalleryImageUrls" AltText="@_item.Name" />
    }
    @((MarkupString)_renderedDetail!)
}
```

- [ ] **Step 5: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: builds with no errors.

- [ ] **Step 6: Run the full test suite (regression check)**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: all tests pass — `ItemTemplateRendererTests` writes its own temp template files per test and doesn't depend on these production `.liquid` files' content, so it's unaffected by this task.

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Templates/Items/item-card.liquid src/MSG.BlazorApp.Infrastructure/Templates/Items/item-detail.liquid src/MSG.BlazorApp.Web/wwwroot/css/items-public.css src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor
git commit -m "feat: redesign item card/detail Liquid templates with responsive theme-aware CSS"
```

---

### Task 4: Manual verification

**Files:** none (verification only)

- [ ] **Step 1: Run the app**

Run: `dotnet run --project src/MSG.BlazorApp.Web`

- [ ] **Step 2: Verify `/items` in a browser**

Check: category chip row appears above the grid (only if at least one active category exists with items), "All" is active by default, clicking a category chip narrows the grid and highlights that chip, cards show a uniform cropped image, clamped 2-line title, and a clear price accent, hovering a card shows elevation, resizing the window down to mobile width keeps the grid/chips usable (chip row scrolls horizontally instead of overflowing).

- [ ] **Step 3: Verify `/items/{id}` in a browser**

Check: category badge, larger title, highlighted price, description in a readable column width, layout holds up at mobile width, existing gallery carousel (when the item has images) still works (prev/next/swipe).

- [ ] **Step 4: Stop the app**

No further action if both pages look correct — this task has no commit (verification-only).
