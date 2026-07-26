# Public Items Pages Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Expose the existing Items catalog to anonymous visitors via a paginated list at `/items` and a detail page at `/items/{id}` with a MudBlazor image gallery, both rendered through Liquid templates.

**Architecture:** Two new Static SSR pages (mirroring the public Posts pages built earlier in this branch) reusing the existing `IItemService`/`IItemCategoryService`. A new `IsActive` flag on both `Item` and `ItemCategory` gates public visibility. A new `IItemTemplateRenderer` (Fluid-based, parallel to `IPostTemplateRenderer`, not shared with it) renders fixed `item-card.liquid`/`item-detail.liquid` templates on-the-fly per request — no pre-rendering, no per-item template selection. The detail page's image gallery is a `MudCarousel` wrapped in a small `@rendermode="InteractiveServer"` "interactive island" component, since Blazor doesn't allow static and interactive content to mix within a single render-mode boundary; this island is the reason the detail page is excluded from output caching while the list page is fully cached.

**Tech Stack:** .NET 10, Blazor Server (Static SSR + one interactive island), EF Core 10 / PostgreSQL, MudBlazor 9.7.0 (`MudCarousel`), Fluid (Liquid template engine), ASP.NET Core Output Caching.

## Global Constraints

- Follow this repo's Clean Architecture layering: Domain <- Contracts <- Application <- Infrastructure <- Web. Do not add new cross-layer references.
- Items has **no feature flag** — unlike Posts/LinkedIn, `IItemService`/`IItemCategoryService` are registered unconditionally. The new public pages use plain `[Inject] IItemService` — do NOT use the `ServiceProvider.GetService<T>()` null-check pattern from Posts, it doesn't apply here.
- Follow the existing file-location convention for Items: services/interfaces live in the flat `Infrastructure/Services/` / `Application/Interfaces/` folders (NOT `Features/Items/` — that per-feature-module isolation is a Posts/LinkedIn-only convention that doesn't apply to Items). Liquid templates go in `Infrastructure/Templates/Items/*.liquid`, a sibling of `Infrastructure/Templates/Posts/`. Web pages go in `Components/Pages/Features/Items/`, alongside the existing `ItemList.razor`/`ItemForm.razor`.
- All user-facing strings go through `IStringLocalizer<SharedResource>` with keys added to **both** `SharedResource.resx` (es, default) and `SharedResource.en-US.resx`. Reuse existing keys (`Items.FieldCategory`, `Items.FieldPrice`, etc.) in the Liquid templates rather than duplicating them.
- Static SSR only for the two new pages — no `@rendermode` on the pages themselves. The one exception is the gallery, a small child component with its own `@rendermode="InteractiveServer"` (an "interactive island" — officially supported for mixing static and interactive content on one page, confirmed via the ASP.NET Core docs' own `<SharedMessage @rendermode="InteractiveServer" .../>` example). Do not use `MudTable`/`MudTablePager` on the public list; pagination must use plain `<a>` links with `[SupplyParameterFromQuery]`, bound as a `string?` and parsed defensively with `int.TryParse` — binding directly to `int` throws an unhandled exception on a non-numeric query value (this exact bug was found and fixed for the Posts pages; do not reintroduce it).
- Only the item marked `IsPrimary` (or, failing that, the first item by `DisplayOrder`) is the "cover"/"featured" image; every other multimedia item is additional gallery content — this convention already exists in `ItemService.MapToDto`'s `CoverImageUrl` projection, reuse it rather than reinventing it.
- After finishing all tasks: `dotnet build MSG.BlazorApp.slnx` then `dotnet test MSG.BlazorApp.slnx`. Report both results before considering the work done.
- Do not merge this branch into `master` without the user's explicit go-ahead.

---

### Task 1: Add `IsActive` to `Item` and `ItemCategory`, with the category-soft-delete query filter fix

**Files:**
- Modify: `src/MSG.BlazorApp.Domain/Entities/Item.cs`
- Modify: `src/MSG.BlazorApp.Domain/Entities/ItemCategory.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs` (`OnModelCreating`)
- Modify: `src/MSG.BlazorApp.Contracts/Items/ItemDto.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Items/CreateItemRequest.cs`, `UpdateItemRequest.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Items/PagedItemRequest.cs`
- Modify: `src/MSG.BlazorApp.Contracts/ItemCategories/ItemCategoryDto.cs`
- Modify: `src/MSG.BlazorApp.Contracts/ItemCategories/CreateItemCategoryRequest.cs`, `UpdateItemCategoryRequest.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`
- Migration: generated via `dotnet ef migrations add`
- Test: `tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs`, `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs`, `tests/MSG.BlazorApp.Tests/Persistence/SoftDeleteTests.cs`

**Interfaces:**
- Consumes: nothing new.
- Produces: `Item.IsActive` / `ItemCategory.IsActive` (`bool`, default `true`); `ItemDto.IsActive` (the item's own flag) and `ItemDto.IsCurrentlyActive` (computed `IsActive && Category is active`); `ItemCategoryDto.IsActive`; `PagedItemRequest.ActiveOnly` (`bool`, default `false`) — later tasks (Task 8) set this to `true` from the public list page.

**A real, subtle EF Core gotcha in this task:** `Item` implements `ISoftDeletableEntity`, so it already gets an automatic `!IsDeleted` query filter from the generic loop at the bottom of `OnModelCreating`. `Item.CategoryId` is also a non-nullable FK to `ItemCategory` (itself soft-deletable) — per this repo's own documented rule ("any AuditableEntity with a non-nullable FK to a SoftDeletableEntity must add HasQueryFilter to avoid orphaned-row reads"), `Item` needs a **combined** filter: `!IsDeleted && !Category.IsDeleted`. EF Core allows only ONE query filter per entity type — if you set the combined filter on `Item` explicitly and then the generic loop later re-applies its own `!IsDeleted`-only filter (because it doesn't know one was already set), it will **silently overwrite** the combined filter, losing the `!Category.IsDeleted` half. The generic loop must be told to skip entities that already have an explicit filter.

- [ ] **Step 1: Write the failing tests**

Add to `tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs`, right after `GetByIdAsync_ProjectsCoverImageFromPrimary`:

```csharp
    [Fact]
    public async Task GetPagedAsync_ActiveOnly_ExcludesInactiveItems()
    {
        await SeedItemAsync(
            MakeItem("Active Item"),
            new Item { Name = "Inactive Item", CurrencyId = _currencyId, CategoryId = _categoryId, Price = 9.99m, IsActive = false });

        var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 25, ActiveOnly = true });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Name == "Active Item");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnly_ExcludesItemsWhoseCategoryIsInactive()
    {
        var inactiveCategory = new ItemCategory { Name = "Discontinued", IsActive = false };
        _db.ItemCategories.Add(inactiveCategory);
        await _db.SaveChangesAsync();

        await SeedItemAsync(
            MakeItem("In Active Category"),
            new Item { Name = "In Inactive Category", CurrencyId = _currencyId, CategoryId = inactiveCategory.Id, Price = 9.99m });

        var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 25, ActiveOnly = true });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Name == "In Active Category");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnlyFalse_StillIncludesInactiveItems()
    {
        await SeedItemAsync(new Item { Name = "Inactive Item", CurrencyId = _currencyId, CategoryId = _categoryId, Price = 9.99m, IsActive = false });

        var result = await _sut.GetPagedAsync(new PagedItemRequest { Page = 0, PageSize = 25 });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Name == "Inactive Item");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsIsCurrentlyActive()
    {
        var item = MakeItem("My Item");
        await SeedItemAsync(item);

        var result = await _sut.GetByIdAsync(item.Id);

        result.Data!.IsActive.Should().BeTrue();
        result.Data.IsCurrentlyActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetByIdAsync_IsCurrentlyActiveFalse_WhenCategoryInactive()
    {
        var inactiveCategory = new ItemCategory { Name = "Discontinued", IsActive = false };
        _db.ItemCategories.Add(inactiveCategory);
        await _db.SaveChangesAsync();
        var item = new Item { Name = "Orphaned", CurrencyId = _currencyId, CategoryId = inactiveCategory.Id, Price = 9.99m };
        await SeedItemAsync(item);

        var result = await _sut.GetByIdAsync(item.Id);

        result.Data!.IsActive.Should().BeTrue();
        result.Data.IsCurrentlyActive.Should().BeFalse();
    }
```

Add to `tests/MSG.BlazorApp.Tests/Persistence/SoftDeleteTests.cs` (this file already exists — it has a shared `_db` field set up in its constructor with a `Mock<ICurrentUserService>` returning `"test-user"`; every existing test in the file just uses `_db` directly, no per-test options/mock setup needed). Add this as a new test in the same class, right after `Remove_OnEntityWithOwnedType_PreservesOwnedPropertyValues`:

```csharp
    [Fact]
    public async Task Remove_ItemCategory_HidesItsItemsToo()
    {
        // Regression test for the combined query filter on Item: a non-nullable FK to a
        // soft-deletable ItemCategory means Item needs BOTH !IsDeleted (its own) AND
        // !Category.IsDeleted, or a soft-deleted category leaves its items still visible.
        var category = new ItemCategory { Name = "Temp Category" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        var currency = new Currency { Name = "US Dollar", ISO = "USD", IsEnabled = true };
        _db.Currencies.Add(currency);
        await _db.SaveChangesAsync();

        var item = new Item { Name = "Temp Item", CurrencyId = currency.Id, CategoryId = category.Id, Price = 1m };
        _db.Items.Add(item);
        await _db.SaveChangesAsync();

        _db.ItemCategories.Remove(category);
        await _db.SaveChangesAsync();

        var visible = await _db.Items.AsNoTracking().FirstOrDefaultAsync(x => x.Id == item.Id);
        visible.Should().BeNull();

        var viaIgnoreFilters = await _db.Items.AsNoTracking().IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == item.Id);
        viaIgnoreFilters.Should().NotBeNull();
    }
```

This file's existing `using` list (`MSG.BlazorApp.Domain.Entities`, `Microsoft.EntityFrameworkCore`) already covers everything this new test needs — no new usings required.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~ItemServiceTests.GetPagedAsync_ActiveOnly|FullyQualifiedName~ItemServiceTests.GetByIdAsync_ReturnsIsCurrentlyActive|FullyQualifiedName~ItemServiceTests.GetByIdAsync_IsCurrentlyActiveFalse|FullyQualifiedName~SoftDeleteTests.Remove_ItemCategory_HidesItsItemsToo"`
Expected: FAIL — compile errors first (`IsActive`/`ActiveOnly`/`IsCurrentlyActive` don't exist yet), then behavioral failures once the properties are added but the filtering logic isn't.

- [ ] **Step 3: Add `IsActive` to the domain entities**

In `src/MSG.BlazorApp.Domain/Entities/Item.cs`:

```csharp
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class Item : SoftDeletableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int CurrencyId { get; set; }
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
    public bool IsActive { get; set; } = true;

    public Currency Currency { get; set; } = default!;
    public ItemCategory Category { get; set; } = default!;
    public ICollection<ItemMultimedia> Multimedia { get; set; } = [];
}
```

In `src/MSG.BlazorApp.Domain/Entities/ItemCategory.cs`:

```csharp
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class ItemCategory : SoftDeletableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; } = true;
}
```

- [ ] **Step 4: Fix the query filter clobbering, and add the combined Item filter**

In `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`, modify the `Item` entity configuration block to add the combined filter:

```csharp
        builder.Entity<Item>(e =>
        {
            e.ToTable("Items");
            e.Property(i => i.Name).HasMaxLength(200).IsRequired();
            e.HasOne(i => i.Currency)
                .WithMany()
                .HasForeignKey(i => i.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Category)
                .WithMany()
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(i => !i.IsDeleted && !i.Category.IsDeleted);
        });
```

Then find the generic soft-delete filter loop near the bottom of `OnModelCreating` (it currently reads exactly like this):

```csharp
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(ISoftDeletableEntity).IsAssignableFrom(entityType.ClrType))
            {
                var param = Expression.Parameter(entityType.ClrType, "e");
                var filter = Expression.Lambda(
                    Expression.Not(Expression.Property(param, nameof(ISoftDeletableEntity.IsDeleted))),
                    param);
                builder.Entity(entityType.ClrType).HasQueryFilter(filter);
            }
        }
```

Add a guard so it skips entities (like `Item`, now) that already have an explicit filter — otherwise this loop runs after the block above and silently overwrites the combined filter with a bare `!IsDeleted`:

```csharp
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(ISoftDeletableEntity).IsAssignableFrom(entityType.ClrType) && entityType.GetQueryFilter() is null)
            {
                var param = Expression.Parameter(entityType.ClrType, "e");
                var filter = Expression.Lambda(
                    Expression.Not(Expression.Property(param, nameof(ISoftDeletableEntity.IsDeleted))),
                    param);
                builder.Entity(entityType.ClrType).HasQueryFilter(filter);
            }
        }
```

- [ ] **Step 5: Generate and apply the migration**

Run:
```powershell
dotnet ef migrations add AddItemAndCategoryActiveFlags --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

Expected: a new migration adding `IsActive` (boolean, default `true`) columns to `Items` and `ItemCategories`. Inspect the generated migration file to confirm both columns have `defaultValue: true` (or the Npgsql equivalent) so existing rows become active by default rather than `NULL`/`false`.

- [ ] **Step 6: Add the new DTO fields**

In `src/MSG.BlazorApp.Contracts/Items/ItemDto.cs`, add two properties:

```csharp
    public bool IsActive { get; init; }
    public bool IsCurrentlyActive { get; init; }
```

(right after `CategoryName`, before `CoverImageUrl`, is a fine spot — exact position doesn't matter, just add both).

In `src/MSG.BlazorApp.Contracts/ItemCategories/ItemCategoryDto.cs`, add:

```csharp
    public bool IsActive { get; init; }
```

In `src/MSG.BlazorApp.Contracts/Items/CreateItemRequest.cs` and `UpdateItemRequest.cs`, add:

```csharp
    public bool IsActive { get; set; } = true;
```

In `src/MSG.BlazorApp.Contracts/ItemCategories/CreateItemCategoryRequest.cs` and `UpdateItemCategoryRequest.cs`, add the same:

```csharp
    public bool IsActive { get; set; } = true;
```

In `src/MSG.BlazorApp.Contracts/Items/PagedItemRequest.cs`, add:

```csharp
    public bool ActiveOnly { get; set; }
```

- [ ] **Step 7: Wire the new fields through `ItemService`**

In `src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs`:

In `GetPagedAsync`, add the active-only filter right after the existing `Search` filter block (before the `SortLabel` switch):

```csharp
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search));
            }

            if (request.ActiveOnly)
            {
                query = query.Where(x => x.IsActive && x.Category.IsActive);
            }
```

In the same method's projection (the `.Select(x => new ItemDto { ... })`), add:

```csharp
                    IsActive = x.IsActive,
                    IsCurrentlyActive = x.IsActive && x.Category.IsActive,
```

In `CreateAsync`, add `IsActive = request.IsActive` to the `new Item { ... }` initializer. In `UpdateAsync`, add `item.IsActive = request.IsActive;` alongside the other field assignments.

In the private `MapToDto(Item x)` helper (used by `GetByIdAsync` and `CreateAsync`'s return value), add:

```csharp
        IsActive = x.IsActive,
        IsCurrentlyActive = x.IsActive && (x.Category?.IsActive ?? false),
```

- [ ] **Step 8: Wire the new field through `ItemCategoryService`**

In `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`: add `IsActive = request.IsActive` to the `new ItemCategory { ... }` initializer in `CreateAsync`, add `cat.IsActive = request.IsActive;` in `UpdateAsync`, and add `IsActive = x.IsActive,` to the private `MapToDto(ItemCategory x)` helper.

- [ ] **Step 9: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~ItemServiceTests|FullyQualifiedName~SoftDeleteTests"`
Expected: PASS — all `ItemServiceTests` (existing + 5 new) and all `SoftDeleteTests` (existing + 1 new).

- [ ] **Step 10: Commit**

```bash
git add src/MSG.BlazorApp.Domain/Entities/Item.cs src/MSG.BlazorApp.Domain/Entities/ItemCategory.cs src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs src/MSG.BlazorApp.Infrastructure/Migrations/ src/MSG.BlazorApp.Contracts/Items/ItemDto.cs src/MSG.BlazorApp.Contracts/Items/CreateItemRequest.cs src/MSG.BlazorApp.Contracts/Items/UpdateItemRequest.cs src/MSG.BlazorApp.Contracts/Items/PagedItemRequest.cs src/MSG.BlazorApp.Contracts/ItemCategories/ItemCategoryDto.cs src/MSG.BlazorApp.Contracts/ItemCategories/CreateItemCategoryRequest.cs src/MSG.BlazorApp.Contracts/ItemCategories/UpdateItemCategoryRequest.cs src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs tests/MSG.BlazorApp.Tests/Persistence/SoftDeleteTests.cs
git commit -m "feat: add IsActive to Item and ItemCategory, fix query filter clobbering"
```

---

### Task 2: Admin UI — Active toggle for items and categories

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemForm.razor`, `.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemList.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryCreateDialog.razor`, `.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryEditDialog.razor`, `.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryList.razor`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, `SharedResource.en-US.resx`

**Interfaces:**
- Consumes: `Item(Category)Dto.IsActive`, `Create/UpdateItem(Category)Request.IsActive` from Task 1.
- Produces: nothing new for later tasks — this is a leaf admin-UI task.

No automated test — Razor component changes, verified by build + manual check per this codebase's convention.

- [ ] **Step 1: Add the resx keys**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, insert right after the `Items.FieldCategory` entry:

```xml
  <data name="Items.FieldIsActive" xml:space="preserve">
    <value>Activo</value>
  </data>
  <data name="Items.ColumnActive" xml:space="preserve">
    <value>Activo</value>
  </data>
```

And right after `ItemCategories.ImageUrl`:

```xml
  <data name="ItemCategories.IsActive" xml:space="preserve">
    <value>Activa</value>
  </data>
  <data name="ItemCategories.ColumnActive" xml:space="preserve">
    <value>Activa</value>
  </data>
```

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, insert the same four keys at the equivalent spots:

```xml
  <data name="Items.FieldIsActive" xml:space="preserve">
    <value>Active</value>
  </data>
  <data name="Items.ColumnActive" xml:space="preserve">
    <value>Active</value>
  </data>
```

```xml
  <data name="ItemCategories.IsActive" xml:space="preserve">
    <value>Active</value>
  </data>
  <data name="ItemCategories.ColumnActive" xml:space="preserve">
    <value>Active</value>
  </data>
```

- [ ] **Step 2: Add the toggle to `ItemForm`**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemForm.razor`, add a switch right after the `Price` field's `MudItem` (still inside the same `MudGrid`):

```razor
                            <MudItem xs="12" sm="6">
                                <MudSwitch T="bool" @bind-Value="_model.IsActive"
                                           Label="@L["Items.FieldIsActive"]"
                                           Color="Color.Primary" />
                            </MudItem>
```

In `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemForm.razor.cs`, in `OnInitializedAsync`'s edit-mode branch, add `_model.IsActive = item.IsActive;` alongside the other `_model.X = item.X;` lines. In `HandleCreate`, add `IsActive = _model.IsActive` to the `new CreateItemRequest { ... }` initializer (note: `_model` is an `UpdateItemRequest` used for both create and edit in this file's existing pattern — its `IsActive` defaults to `true` from Task 1, so a new item is active unless explicitly toggled off during creation).

- [ ] **Step 3: Show the Active column in `ItemList`**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemList.razor`, add a column header right before `Items.ColumnActions`:

```razor
                    <MudTh>@L["Items.ColumnActive"]</MudTh>
```

And the corresponding cell in `RowTemplate`, right before the actions `MudTd`:

```razor
                    <MudTd>
                        <MudChip T="string" Color="@(context.IsActive ? Color.Success : Color.Default)" Size="Size.Small">
                            @(context.IsActive ? L["Common.Yes"] : L["Common.No"])
                        </MudChip>
                    </MudTd>
```

(`Common.Yes`/`Common.No` already exist in the shared resx from the Posts work — no new keys needed here.)

- [ ] **Step 4: Add the toggle to the category create/edit dialogs**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryCreateDialog.razor`, add a switch right after the `MultimediaUpload` `MudItem`:

```razor
                <MudItem xs="12">
                    <MudSwitch T="bool" @bind-Value="_model.IsActive"
                               Label="@L["ItemCategories.IsActive"]"
                               Color="Color.Primary" />
                </MudItem>
```

In `ItemCategoryCreateDialog.razor.cs`, `_model` is a `CreateItemCategoryRequest` — its `IsActive` already defaults to `true` from Task 1, no code-behind change needed beyond the markup binding above.

In `src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryEditDialog.razor`, add the same switch in the same relative position. In `ItemCategoryEditDialog.razor.cs`, find where `_model` (an `UpdateItemCategoryRequest`) is populated from the loaded `ItemCategoryDto` (in its load/`OnInitializedAsync`-equivalent method) and add `_model.IsActive = category.IsActive;` alongside the other field assignments.

- [ ] **Step 5: Show the Active column in `ItemCategoryList`**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryList.razor`, add the header and cell the same way as Step 3, using `ItemCategories.ColumnActive` and `context.IsActive`.

- [ ] **Step 6: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 7: Manual verification**

Start the app, log in, open `/catalog/items/new` and `/catalog/item-categories` — confirm the Active switch appears, defaults to on, and can be toggled off; confirm the list pages show the new Active column with a correct chip.

- [ ] **Step 8: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemForm.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemForm.razor.cs src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemList.razor src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryCreateDialog.razor src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryEditDialog.razor src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryEditDialog.razor.cs src/MSG.BlazorApp.Web/Components/Pages/Features/ItemCategories/ItemCategoryList.razor src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add Active toggle to admin Item and ItemCategory forms"
```

---

### Task 3: `PublicItemsRoute` and wiring it into the render-mode switch, output-cache policy, and antiforgery-cookie stripper

**Files:**
- Create: `src/MSG.BlazorApp.Web/Routing/PublicItemsRoute.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/App.razor`
- Modify: `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Web/Program.cs`

**Interfaces:**
- Consumes: `PublicPostsRoute.Matches(PathString)` (existing, from the Posts work).
- Produces: `PublicItemsRoute.Matches(PathString)` (true for `/items` and `/items/{id}`, used for the static-SSR render-mode decision) and `PublicItemsRoute.IsCacheable(PathString)` (true for `/items` only, NOT `/items/{id}` — used for output caching and the antiforgery-cookie strip, since the detail page will embed a live interactive island in Task 6 and can't be safely cached or have its antiforgery cookie stripped the way a genuinely static page can).

No automated test — pure routing/pipeline wiring, verified by build + the live checks in Task 9.

- [ ] **Step 1: Create the route helper**

```csharp
// src/MSG.BlazorApp.Web/Routing/PublicItemsRoute.cs
using Microsoft.AspNetCore.Http;

namespace MSG.BlazorApp.Web.Routing;

public static class PublicItemsRoute
{
    public static bool Matches(PathString path) => path.StartsWithSegments("/items");

    public static bool IsCacheable(PathString path) => path == "/items";
}
```

- [ ] **Step 2: Extend the render-mode switch in `App.razor`**

In `src/MSG.BlazorApp.Web/Components/App.razor`, change:

```csharp
    private IComponentRenderMode? RenderModeForPage =>
        RequestContext is not null && MSG.BlazorApp.Web.Routing.PublicPostsRoute.Matches(RequestContext.Request.Path)
            ? null
            : new InteractiveServerRenderMode(prerender: false);
```

to:

```csharp
    private IComponentRenderMode? RenderModeForPage =>
        RequestContext is not null
        && (MSG.BlazorApp.Web.Routing.PublicPostsRoute.Matches(RequestContext.Request.Path)
            || MSG.BlazorApp.Web.Routing.PublicItemsRoute.Matches(RequestContext.Request.Path))
            ? null
            : new InteractiveServerRenderMode(prerender: false);
```

- [ ] **Step 3: Extend the output-cache policy predicate**

In `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`, change:

```csharp
            options.AddPolicy("PostsPublic", policy => policy
                .With(ctx => PublicPostsRoute.Matches(ctx.HttpContext.Request.Path))
```

to:

```csharp
            options.AddPolicy("PostsPublic", policy => policy
                .With(ctx => PublicPostsRoute.Matches(ctx.HttpContext.Request.Path)
                    || PublicItemsRoute.IsCacheable(ctx.HttpContext.Request.Path))
```

(the rest of the policy — `.Tag("posts")`, `.Expire(...)`, `.VaryByValue(...)` — stays as-is; the `"posts"` tag now also covers `/items`, which is fine since Task 5's cache-eviction call already uses the same tag name convention and Task 7 will add its own eviction call using a `"items"` tag on top of it via a second `.Tag(...)` call — see Task 7 for the exact code).

- [ ] **Step 4: Extend the antiforgery-cookie stripper**

In `src/MSG.BlazorApp.Web/Program.cs`, change:

```csharp
        context.Response.OnStarting(() =>
        {
            if (PublicPostsRoute.Matches(context.Request.Path))
            {
                context.Response.Headers.Remove("Set-Cookie");
            }
            return Task.CompletedTask;
        });
```

to:

```csharp
        context.Response.OnStarting(() =>
        {
            if (PublicPostsRoute.Matches(context.Request.Path) || PublicItemsRoute.IsCacheable(context.Request.Path))
            {
                context.Response.Headers.Remove("Set-Cookie");
            }
            return Task.CompletedTask;
        });
```

- [ ] **Step 5: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Web/Routing/PublicItemsRoute.cs src/MSG.BlazorApp.Web/Components/App.razor src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs src/MSG.BlazorApp.Web/Program.cs
git commit -m "feat: wire PublicItemsRoute into render-mode, output-cache, and antiforgery pipeline"
```

---

### Task 4: Generalize `PublicLayout` with an Items nav link

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/PublicLayout.razor`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, `SharedResource.en-US.resx`

**Interfaces:**
- Consumes: nothing new.
- Produces: a visible "Items" nav link in the shared public app bar, alongside the existing "Posts" link — consumed by every page that uses `@layout PublicLayout`, including the new pages in later tasks.

No automated test — layout markup, verified by build + manual check.

- [ ] **Step 1: Add the resx key**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, insert right after `Posts.PublicListTitle`:

```xml
  <data name="Items.PublicListTitle" xml:space="preserve">
    <value>Catálogo</value>
  </data>
```

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, at the equivalent spot:

```xml
  <data name="Items.PublicListTitle" xml:space="preserve">
    <value>Catalog</value>
  </data>
```

- [ ] **Step 2: Add the nav link**

In `src/MSG.BlazorApp.Web/Components/Layout/PublicLayout.razor`, change:

```razor
    <MudAppBar Elevation="1">
        <MudLink Href="/posts" Underline="Underline.None" Color="Color.Inherit">
            <MudText Typo="Typo.h6">@L["Posts.PublicListTitle"]</MudText>
        </MudLink>
        <MudSpacer />
        @if (ShowLoginLink)
        {
            <MudLink Href="/login" Underline="Underline.None" Color="Color.Inherit">@L["Auth.SignIn"]</MudLink>
        }
    </MudAppBar>
```

to:

```razor
    <MudAppBar Elevation="1">
        <MudLink Href="/posts" Underline="Underline.None" Color="Color.Inherit" Class="mr-4">
            <MudText Typo="Typo.h6">@L["Posts.PublicListTitle"]</MudText>
        </MudLink>
        <MudLink Href="/items" Underline="Underline.None" Color="Color.Inherit">
            <MudText Typo="Typo.h6">@L["Items.PublicListTitle"]</MudText>
        </MudLink>
        <MudSpacer />
        @if (ShowLoginLink)
        {
            <MudLink Href="/login" Underline="Underline.None" Color="Color.Inherit">@L["Auth.SignIn"]</MudLink>
        }
    </MudAppBar>
```

- [ ] **Step 3: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Layout/PublicLayout.razor src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add Items nav link to the shared public layout"
```

---

### Task 5: `IItemTemplateRenderer` and the two Liquid templates

**Files:**
- Create: `src/MSG.BlazorApp.Application/Interfaces/IItemTemplateRenderer.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Services/ItemTemplateRenderer.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/Items/item-card.liquid`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/Items/item-detail.liquid`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Web/appsettings.json` (Items templates path config)
- Test: `tests/MSG.BlazorApp.Tests/Services/ItemTemplateRendererTests.cs`

**Interfaces:**
- Consumes: `ItemDto` (Task 1's fields included).
- Produces: `IItemTemplateRenderer.RenderAsync(string templateId, ItemDto item, CancellationToken ct = default) : Task<string>` — Task 8/9 call this with `"item-card"` and `"item-detail"` respectively.

Unlike `PostTemplateRenderer`, `Item` has no per-entity `Language` field, so there is no per-item culture to swap to — labels resolve directly against the ambient `CultureInfo.CurrentUICulture` (the visitor's own culture cookie), and price is passed pre-formatted (`"F2"`, matching the existing admin list's `{CurrencyISO} {Price:F2}` convention) rather than relying on Fluid's culture-aware number filters. This keeps the renderer meaningfully simpler than `PostTemplateRenderer` — do not add a `CultureInfo` swap or `TemplateContext.CultureInfo` override here, there's nothing that needs it.

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Services/ItemTemplateRendererTests.cs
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
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~ItemTemplateRendererTests"`
Expected: FAIL with compile errors (`ItemTemplateRenderer`/`ItemTemplateSettings` don't exist yet).

- [ ] **Step 3: Create the settings class and interface**

```csharp
// src/MSG.BlazorApp.Infrastructure/Services/ItemTemplateSettings.cs
namespace MSG.BlazorApp.Infrastructure.Services;

public class ItemTemplateSettings
{
    public string TemplatesPath { get; set; } = string.Empty;
}
```

```csharp
// src/MSG.BlazorApp.Application/Interfaces/IItemTemplateRenderer.cs
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IItemTemplateRenderer
{
    Task<string> RenderAsync(string templateId, ItemDto item, CancellationToken ct = default);
}
```

- [ ] **Step 4: Implement the renderer**

```csharp
// src/MSG.BlazorApp.Infrastructure/Services/ItemTemplateRenderer.cs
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
            price = item.Price.ToString("F2"),
            currency_iso = item.CurrencyISO,
            category_name = item.CategoryName,
            cover_image_url = item.CoverImageUrl ?? string.Empty,
            labels
        };

        var model = new { item = itemModel };

        _templateOptions.MemberAccessStrategy.Register(itemModel.GetType());
        _templateOptions.MemberAccessStrategy.Register(labels.GetType());

        var context = new TemplateContext(model, _templateOptions);
        var writer = new StringWriter();
        await template.RenderAsync(writer, HtmlEncoder.Default, context);
        return writer.ToString();
    }
}
```

- [ ] **Step 5: Create the two template files**

```liquid
{% comment %} src/MSG.BlazorApp.Infrastructure/Templates/Items/item-card.liquid {% endcomment %}
<article class="item-card">
	{% if item.cover_image_url != "" %}
	<img class="item-cover" src="{{ item.cover_image_url }}" alt="{{ item.name }}" />
	{% endif %}
	<h3>{{ item.name }}</h3>
	<div class="item-category">{{ item.category_name }}</div>
	<div class="item-price">{{ item.currency_iso }} {{ item.price }}</div>
</article>
```

```liquid
{% comment %} src/MSG.BlazorApp.Infrastructure/Templates/Items/item-detail.liquid {% endcomment %}
<article class="item-detail">
	<h1>{{ item.name }}</h1>
	<div class="item-meta">
		<span>{{ item.labels.category }}: {{ item.category_name }}</span>
		<span>{{ item.labels.price }}: {{ item.currency_iso }} {{ item.price }}</span>
	</div>
	{% if item.cover_image_url != "" %}
	<img class="item-cover-fallback" src="{{ item.cover_image_url }}" alt="{{ item.name }}" />
	{% endif %}
	<div class="item-description">{{ item.description }}</div>
</article>
```

(The `item-cover-fallback` image in the detail template is intentional graceful degradation for crawlers/no-JS visitors — the interactive gallery carousel built in Task 6 is layered on the page separately, not inside this Liquid output.)

- [ ] **Step 6: Register the templates path setting and the renderer**

In `src/MSG.BlazorApp.Web/appsettings.json`, add a sibling entry to the existing `"Posts"` section:

```json
  "Items": {
    "TemplatesPath": "Templates/Items"
  },
```

In `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, add near the existing `IItemService`/`IItemCategoryService`/`IItemMultimediaService` registrations (unconditional — Items has no feature flag):

```csharp
        services.Configure<ItemTemplateSettings>(configuration.GetSection("Items"));
        services.AddSingleton<IItemTemplateRenderer, ItemTemplateRenderer>();
```

Also add the `.liquid` files as copy-to-output content, mirroring how Posts' templates are configured. In `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`, find the existing `<Content Include="Templates\**\*.liquid">` item — it already globs the whole `Templates` folder recursively, so the new `Templates/Items/*.liquid` files are automatically included; no csproj change needed (verify this in Step 8 below by checking the built output directory).

- [ ] **Step 7: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~ItemTemplateRendererTests"`
Expected: PASS — all 4 tests.

- [ ] **Step 8: Build and confirm the templates are copied to the output directory**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: 0 errors. Then confirm `src/MSG.BlazorApp.Infrastructure/bin/Debug/net10.0/Templates/Items/item-card.liquid` and `item-detail.liquid` both exist (proving the existing csproj glob picked up the new folder without modification).

- [ ] **Step 9: Commit**

```bash
git add src/MSG.BlazorApp.Application/Interfaces/IItemTemplateRenderer.cs src/MSG.BlazorApp.Infrastructure/Services/ItemTemplateRenderer.cs src/MSG.BlazorApp.Infrastructure/Services/ItemTemplateSettings.cs src/MSG.BlazorApp.Infrastructure/Templates/Items/ src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs src/MSG.BlazorApp.Web/appsettings.json tests/MSG.BlazorApp.Tests/Services/ItemTemplateRendererTests.cs
git commit -m "feat: add IItemTemplateRenderer and item-card/item-detail Liquid templates"
```

---

### Task 6: `ItemGalleryCarousel` — the interactive-island gallery component

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemGalleryCarousel.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemGalleryCarousel.razor.cs`

**Interfaces:**
- Consumes: nothing new.
- Produces: `ItemGalleryCarousel` component with `[Parameter] IReadOnlyList<string> ImageUrls` and `[Parameter] string AltText` — consumed by Task 8's detail page. Its own top-level `@rendermode="InteractiveServer"` directive makes it an interactive island when embedded in the otherwise-static detail page; both parameters are plain strings/a list of strings, satisfying the JSON-serializability requirement for parameters crossing a static-to-interactive boundary.

No automated test — interactive Razor component, verified by build + the manual carousel-interactivity check in Task 9.

- [ ] **Step 1: Create the code-behind**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemGalleryCarousel.razor.cs
using Microsoft.AspNetCore.Components;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Items;

public partial class ItemGalleryCarousel
{
    [Parameter] public IReadOnlyList<string> ImageUrls { get; set; } = [];
    [Parameter] public string AltText { get; set; } = string.Empty;
}
```

- [ ] **Step 2: Create the component markup**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemGalleryCarousel.razor *@
@rendermode InteractiveServer

@if (ImageUrls.Count > 0)
{
    <MudCarousel Class="item-gallery-carousel" ItemsSource="@ImageUrls" TData="string"
                 ShowArrows="true" ShowBullets="@(ImageUrls.Count > 1)" AutoCycle="false"
                 Style="height:400px;">
        <ItemTemplate>
            <img src="@context" alt="@AltText" style="width:100%;height:100%;object-fit:contain;" />
        </ItemTemplate>
    </MudCarousel>
}
```

**Note for the implementer:** `MudCarousel`'s exact parameter names (`ItemsSource`/`ItemTemplate` vs. explicit `<MudCarouselItem>` children — MudBlazor 9.x supports both patterns) should be verified against this project's installed MudBlazor version via IntelliSense/build feedback the moment you write this file — if `ItemsSource`/`TData`/`ItemTemplate` don't compile as written, switch to the explicit-children form:

```razor
    <MudCarousel Class="item-gallery-carousel" ShowArrows="true" ShowBullets="@(ImageUrls.Count > 1)" AutoCycle="false" Style="height:400px;">
        @foreach (var url in ImageUrls)
        {
            <MudCarouselItem>
                <img src="@url" alt="@AltText" style="width:100%;height:100%;object-fit:contain;" />
            </MudCarouselItem>
        }
    </MudCarousel>
```

Either form satisfies this task's interface (a component taking `ImageUrls`/`AltText` and rendering a real, interactive `MudCarousel`) — pick whichever actually compiles against the installed package version, and note in your report which one you used.

- [ ] **Step 3: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors. If `MudCarousel`'s API doesn't match either form above, adjust based on the compiler's error messages (missing member names) rather than guessing further — report exactly what changed if so.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemGalleryCarousel.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Items/ItemGalleryCarousel.razor.cs
git commit -m "feat: add ItemGalleryCarousel interactive-island gallery component"
```

---

### Task 7: Wire output-cache eviction into `ItemService`/`ItemCategoryService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`
- Modify: `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs` (add the `"items"` tag to the shared cache policy)
- Test: `tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs`, `ItemCategoryServiceTests.cs`

**Interfaces:**
- Consumes: `Microsoft.AspNetCore.OutputCaching.IOutputCacheStore` (already transitively available in `MSG.BlazorApp.Infrastructure`, same as `PostService`'s usage — confirmed working there).
- Produces: every successful `ItemService.CreateAsync`/`UpdateAsync`/`DeleteAsync` AND `ItemCategoryService.CreateAsync`/`UpdateAsync`/`DeleteAsync` now evicts the `"items"` output-cache tag, so an admin edit is reflected on `/items` immediately rather than after the 10-minute expiry. A category becoming inactive must also evict `/items`, since it can change which items are publicly visible — that's why `ItemCategoryService` needs this too, not just `ItemService`.

- [ ] **Step 1: Write the failing tests**

Add to `tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs`. First add the mock field and update the constructor:

```csharp
public class ItemServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ItemService _sut;
    private readonly Mock<ICurrentUserService> _currentUser;
    private readonly Mock<IOutputCacheStore> _cacheStore = new();
    private int _currencyId;
    private int _categoryId;

    public ItemServiceTests()
    {
        _currentUser = new Mock<ICurrentUserService>();
        _currentUser.Setup(s => s.UserId).Returns("test-user-id");
        _currentUser.Setup(s => s.IsAdmin).Returns(false);
        _currentUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, _currentUser.Object);
        _sut = new ItemService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, _cacheStore.Object, NullLogger<ItemService>.Instance);

        SeedReferencesAsync().GetAwaiter().GetResult();
    }
```

Add `using Microsoft.AspNetCore.OutputCaching;` to the top of the file. Then add these new tests, after `GetByIdAsync_IsCurrentlyActiveFalse_WhenCategoryInactive`:

```csharp
    [Fact]
    public async Task CreateAsync_EvictsItemsCacheTag()
    {
        var request = new CreateItemRequest { Name = "Cache Evict Item", CurrencyId = _currencyId, CategoryId = _categoryId, Price = 9.99m };

        await _sut.CreateAsync(request);

        _cacheStore.Verify(c => c.EvictByTagAsync("items", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_EvictsItemsCacheTag()
    {
        var item = MakeItem("To Update");
        await SeedItemAsync(item);

        await _sut.UpdateAsync(new UpdateItemRequest { Id = item.Id, Name = "Updated", CurrencyId = _currencyId, CategoryId = _categoryId, Price = 9.99m });

        _cacheStore.Verify(c => c.EvictByTagAsync("items", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_EvictsItemsCacheTag()
    {
        var item = MakeItem("To Delete");
        await SeedItemAsync(item);

        await _sut.DeleteAsync(item.Id);

        _cacheStore.Verify(c => c.EvictByTagAsync("items", It.IsAny<CancellationToken>()), Times.Once);
    }
```

In `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs`, add `using Microsoft.AspNetCore.OutputCaching;` to the top, add a `private readonly Mock<IOutputCacheStore> _cacheStore = new();` field alongside the existing `_db`/`_sut` fields, and change the `_sut` construction line in the constructor from:

```csharp
        _sut = new ItemCategoryService(new TestDbContextFactory(options, currentUser.Object), env.Object, currentUser.Object, NullLogger<ItemCategoryService>.Instance);
```

to:

```csharp
        _sut = new ItemCategoryService(new TestDbContextFactory(options, currentUser.Object), env.Object, currentUser.Object, _cacheStore.Object, NullLogger<ItemCategoryService>.Instance);
```

Then add:

```csharp
    [Fact]
    public async Task CreateAsync_EvictsItemsCacheTag()
    {
        var request = new CreateItemCategoryRequest { Name = "New Category" };

        await _sut.CreateAsync(request);

        _cacheStore.Verify(c => c.EvictByTagAsync("items", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_EvictsItemsCacheTag()
    {
        var category = new ItemCategory { Name = "Original" };
        _db.ItemCategories.Add(category);
        await _db.SaveChangesAsync();

        await _sut.UpdateAsync(new UpdateItemCategoryRequest { Id = category.Id, Name = "Updated" });

        _cacheStore.Verify(c => c.EvictByTagAsync("items", It.IsAny<CancellationToken>()), Times.Once);
    }
```

(Adapt field/constructor names to whatever `ItemCategoryServiceTests.cs` already calls its DB context and current-user mock — read the file first to match its exact existing conventions before editing.)

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~CacheTag"`
Expected: FAIL — compile errors (constructor signature mismatch) until Step 3 is done.

- [ ] **Step 3: Inject `IOutputCacheStore` and evict on writes**

In `src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs`, add the using, constructor param, and eviction calls (mirroring exactly how `PostService` does this):

```csharp
using Microsoft.AspNetCore.OutputCaching;
```

```csharp
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly IOutputCacheStore _cacheStore;
    private readonly ILogger<ItemService> _logger;

    public ItemService(
        IDbContextFactory<AppDbContext> dbFactory,
        ICurrentUserService currentUser,
        IOutputCacheStore cacheStore,
        ILogger<ItemService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _cacheStore = cacheStore;
        _logger = logger;
    }
```

Then add `await _cacheStore.EvictByTagAsync("items", ct);` right before the final `return ServiceResult...Ok(...)`/`return ServiceResult.Ok();` line in `CreateAsync`, `UpdateAsync`, and `DeleteAsync` (after `SaveChangesAsync`, on the success path only — same placement `PostService` uses).

In `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`, add `using Microsoft.AspNetCore.OutputCaching;`, then change the constructor from:

```csharp
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IWebHostEnvironment _env;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<ItemCategoryService> _logger;

    private const string UploadFolder = "ItemCategories";

    public ItemCategoryService(
        IDbContextFactory<AppDbContext> dbFactory,
        IWebHostEnvironment env,
        ICurrentUserService currentUser,
        ILogger<ItemCategoryService> logger)
    {
        _dbFactory = dbFactory;
        _env = env;
        _currentUser = currentUser;
        _logger = logger;
    }
```

to:

```csharp
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IWebHostEnvironment _env;
    private readonly ICurrentUserService _currentUser;
    private readonly IOutputCacheStore _cacheStore;
    private readonly ILogger<ItemCategoryService> _logger;

    private const string UploadFolder = "ItemCategories";

    public ItemCategoryService(
        IDbContextFactory<AppDbContext> dbFactory,
        IWebHostEnvironment env,
        ICurrentUserService currentUser,
        IOutputCacheStore cacheStore,
        ILogger<ItemCategoryService> logger)
    {
        _dbFactory = dbFactory;
        _env = env;
        _currentUser = currentUser;
        _cacheStore = cacheStore;
        _logger = logger;
    }
```

Then add `await _cacheStore.EvictByTagAsync("items", ct);` right before the success return in `CreateAsync` (`return ServiceResult<ItemCategoryDto>.Ok(MapToDto(entity));`), `UpdateAsync` (`return ServiceResult.Ok();`), and `DeleteAsync` (its own `return ServiceResult.Ok();`, placed after the existing `TryDeleteImageFile(imageUrl);` call).

- [ ] **Step 4: Add the `"items"` tag to the shared cache policy**

In `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`, add a second `.Tag(...)` call to the existing policy:

```csharp
            options.AddPolicy("PostsPublic", policy => policy
                .With(ctx => PublicPostsRoute.Matches(ctx.HttpContext.Request.Path)
                    || PublicItemsRoute.IsCacheable(ctx.HttpContext.Request.Path))
                .Tag("public-content")
                .Expire(TimeSpan.FromMinutes(10))
                .VaryByValue(ctx => new KeyValuePair<string, string>(
                    "culture", ctx.Request.Cookies[".AspNetCore.Culture"] ?? "default")));
```

(**Corrected after final review:** the original plan called for two tags, `"posts"` and `"items"`, on the claim that a `/posts` response would carry only the `"posts"` tag and a `/items` response only the `"items"` tag. That claim is false. `.With(...)` decides only whether the policy is *enabled* for a request; once enabled, ASP.NET Core's output caching applies **every** `.Tag(...)` on the policy unconditionally to that cache entry — `OutputCachePolicyBuilder` has no notion of a conditional tag. Two tags would therefore mean every cached `/posts` response also carries `"items"` and vice versa, so `EvictByTagAsync("items", ...)` would purge Posts pages too. Per-feature tag isolation simply isn't achievable with this policy shape, so a **single shared tag `"public-content"`** is used instead and all eviction call sites in `PostService`, `ItemService`, and `ItemCategoryService` evict that one tag. Over-eviction — a Post write clearing `/items` and vice versa — is intentional and accepted as low-cost: it is never a correctness or staleness problem (evicting too much only costs extra cache misses), and the policy's 10-minute `.Expire(...)` is already the ceiling on how long any entry lives anyway.)

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~ItemServiceTests|FullyQualifiedName~ItemCategoryServiceTests"`
Expected: PASS — all tests in both files.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs
git commit -m "feat: evict items output-cache tag on create/update/delete"
```

---

### Task 8: Public item list page (`/items`)

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, `SharedResource.en-US.resx`

**Interfaces:**
- Consumes: `IItemService.GetPagedAsync` (with `ActiveOnly = true`), `IItemTemplateRenderer.RenderAsync("item-card", item, ct)`.
- Produces: the `/items` route.

No automated test — Static SSR page, verified by build + manual browser check in Task 9.

- [ ] **Step 1: Add the resx keys**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, insert right after `Items.PublicListTitle` (added in Task 4):

```xml
  <data name="Items.PublicListEmpty" xml:space="preserve">
    <value>Todavía no hay ítems.</value>
  </data>
  <data name="Items.PublicPrevious" xml:space="preserve">
    <value>Anterior</value>
  </data>
  <data name="Items.PublicNext" xml:space="preserve">
    <value>Siguiente</value>
  </data>
```

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, at the equivalent spot:

```xml
  <data name="Items.PublicListEmpty" xml:space="preserve">
    <value>No items yet.</value>
  </data>
  <data name="Items.PublicPrevious" xml:space="preserve">
    <value>Previous</value>
  </data>
  <data name="Items.PublicNext" xml:space="preserve">
    <value>Next</value>
  </data>
```

- [ ] **Step 2: Create the code-behind**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor.cs
using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Items;

public partial class PublicItemList
{
    private const int PageSize = 12;

    [Inject] private IItemService ItemService { get; set; } = default!;
    [Inject] private IItemTemplateRenderer TemplateRenderer { get; set; } = default!;

    [SupplyParameterFromQuery(Name = "page")] private string? PageRaw { get; set; }

    private PagedResultView? _result;
    private Dictionary<int, string> _renderedCards = [];

    private bool HasPrevious => _result is not null && _result.Page > 0;
    private bool HasNext => _result is not null && (_result.Page + 1) * _result.PageSize < _result.TotalCount;

    protected override async Task OnInitializedAsync()
    {
        var page = int.TryParse(PageRaw, out var parsedPage) && parsedPage >= 0 ? parsedPage : 0;
        var result = await ItemService.GetPagedAsync(new PagedItemRequest
        {
            Page = page,
            PageSize = PageSize,
            ActiveOnly = true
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

    private sealed class PagedResultView
    {
        public IReadOnlyList<ItemDto> Items { get; init; } = [];
        public int Page { get; init; }
        public int PageSize { get; init; }
        public int TotalCount { get; init; }
    }
}
```

- [ ] **Step 3: Create the page markup**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor *@
@page "/items"
@layout PublicLayout
@inject IStringLocalizer<SharedResource> L

<AppPageTitle Title="@L["Items.PublicListTitle"]" />

<MudText Typo="Typo.h3" Class="mb-6">@L["Items.PublicListTitle"]</MudText>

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
            <MudButton Variant="Variant.Outlined" Href="@($"/items?page={_result!.Page - 1}")">@L["Items.PublicPrevious"]</MudButton>
        }
        else
        {
            <span></span>
        }
        @if (HasNext)
        {
            <MudButton Variant="Variant.Outlined" Href="@($"/items?page={_result!.Page + 1}")">@L["Items.PublicNext"]</MudButton>
        }
    </div>
}
```

(Unlike the public Posts pages, there is no feature-disabled branch here — Items has no feature flag, so `IItemService` always resolves.)

- [ ] **Step 4: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemList.razor.cs src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add public Items list page at /items"
```

---

### Task 9: Public item detail page (`/items/{id}`)

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, `SharedResource.en-US.resx`

**Interfaces:**
- Consumes: `IItemService.GetByIdAsync`, `IItemTemplateRenderer.RenderAsync("item-detail", item, ct)`, `ItemGalleryCarousel` (Task 6).
- Produces: the `/items/{id}` route.

No automated test — Static SSR page (with one interactive island), verified by build + manual browser check in Task 10 (including confirming the carousel is genuinely interactive and the page correctly does NOT get cached).

- [ ] **Step 1: Add the resx keys**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, insert right after `Items.PublicNext` (added in Task 8):

```xml
  <data name="Items.PublicNotFoundTitle" xml:space="preserve">
    <value>Ítem no encontrado</value>
  </data>
  <data name="Items.PublicNotFoundMessage" xml:space="preserve">
    <value>El ítem que buscás no existe o ya no está disponible.</value>
  </data>
```

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, at the equivalent spot:

```xml
  <data name="Items.PublicNotFoundTitle" xml:space="preserve">
    <value>Item not found</value>
  </data>
  <data name="Items.PublicNotFoundMessage" xml:space="preserve">
    <value>The item you're looking for doesn't exist or is no longer available.</value>
  </data>
```

- [ ] **Step 2: Create the code-behind**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Items;

public partial class PublicItemDetail
{
    [Inject] private IItemService ItemService { get; set; } = default!;
    [Inject] private IItemTemplateRenderer TemplateRenderer { get; set; } = default!;

    [CascadingParameter] private HttpContext? HttpCtx { get; set; }

    [Parameter] public int Id { get; set; }

    private ItemDto? _item;
    private string? _renderedDetail;
    private bool _notFound;

    protected override async Task OnInitializedAsync()
    {
        var result = await ItemService.GetByIdAsync(Id);
        if (!result.Success || result.Data is null || !result.Data.IsCurrentlyActive)
        {
            _notFound = true;
            if (HttpCtx is not null) HttpCtx.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        _item = result.Data;
        _renderedDetail = await TemplateRenderer.RenderAsync("item-detail", _item);
    }

    private IReadOnlyList<string> GalleryImageUrls =>
        _item?.Multimedia
            .Where(m => m.MediaType == MSG.BlazorApp.Domain.Enums.MediaType.Image)
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.DisplayOrder)
            .Select(m => m.FileUrl)
            .ToList()
        ?? [];
}
```

- [ ] **Step 3: Create the page markup**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor *@
@page "/items/{Id:int}"
@layout PublicLayout
@inject IStringLocalizer<SharedResource> L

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

(This detail page's route is `/items/{Id:int}` — an unparseable segment simply doesn't match the route at all under ASP.NET Core's route constraint system, so there's no equivalent of the public list page's `?page=abc` bug to guard against here; a non-numeric `/items/abc` falls through to the app's normal not-found handling rather than reaching this component.)

- [ ] **Step 4: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Items/PublicItemDetail.razor.cs src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add public Items detail page at /items/{id} with gallery carousel"
```

---

### Task 10: Full verification pass

**Files:** none (verification only)

- [ ] **Step 1: Full build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 2: Full test run**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass (the pre-existing suite plus every new test from Tasks 1, 5, and 7).

- [ ] **Step 3: Manual/live verification checklist**

Start the app (`dotnet run --project src/MSG.BlazorApp.Web --launch-profile http`) and, from a clean/anonymous session:

- [ ] `/items` renders only active items whose category is also active, as cards, using `PublicLayout` — set an item or its category to inactive in the admin UI and confirm it disappears from `/items` on the very next request (proving the eviction from Task 7 actually fires, not just the 10-minute expiry).
- [ ] `curl -I http://localhost:5138/items` twice in a row shows an `Age` header and no `Set-Cookie` on the second request — confirms the list page is genuinely cached (same evidence pattern used for `/posts`).
- [ ] Clicking an item card navigates to `/items/{id}` and renders the Liquid-templated name/description/price/category, plus a genuinely interactive `MudCarousel` gallery (prev/next arrows or swipe actually change the visible image — this is the one thing curl cannot verify, it needs a real browser).
- [ ] `curl -I http://localhost:5138/items/{a-real-id}` does NOT show an `Age` header even on repeated requests — confirms the detail page is correctly excluded from output caching (the explicit trade-off from this plan's Task 3/7).
- [ ] `curl -I http://localhost:5138/items/999999` (a nonexistent Id) returns HTTP 404, and the rendered page shows the "Item not found" message.
- [ ] Set an existing item's `IsActive` to `false` (or its category's) in the admin UI, then load `/items/{that-item-id}` directly by URL — confirms it now 404s rather than being viewable by a direct link.
- [ ] `/posts` and `/posts/{seoUrl}` still behave exactly as before (200 with real markup, 404 on a bad slug, `/posts` cached) — confirms nothing in Tasks 3/7's shared-pipeline changes regressed the existing Posts pages.
- [ ] `/login`, `/dashboard`, and `/Error` are still unaffected (sanity check that the render-mode switch extension in Task 3 didn't touch anything outside the `/items`/`/posts` paths).

Stop the dev server by its own PID only (never a broad "kill all dotnet" command) when done.

- [ ] **Step 4: Report results**

Report the build result, test result (pass/fail counts), and the outcome of every checklist item to the user before considering the feature complete. If any item fails, treat it the same way the Posts work did: root-cause it, fix it, and re-verify live — don't just note it and move on.
