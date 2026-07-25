# Public Posts Pages Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Expose the existing Posts Manager content to anonymous visitors via two new pages — a paginated list at `/posts` and a detail page at `/posts/{seoUrl}` — with output caching, real HTTP 404s, and correct SEO metadata.

**Architecture:** Two new Static SSR (no `@rendermode`) Razor components under a new minimal `PublicLayout`, backed by the existing `IPostService` with a new `ActiveOnly` filter. Output caching is applied once to the shared Blazor endpoint via a path-predicate policy (not per-component attributes, which Blazor doesn't support), with tag-based eviction wired into `PostService`'s write methods.

**Tech Stack:** .NET 10, Blazor Server (Static SSR for the new pages), EF Core 10 / PostgreSQL, MudBlazor 9.7.0, ASP.NET Core Output Caching (`Microsoft.AspNetCore.OutputCaching`, part of the shared framework — already transitively referenced in `MSG.BlazorApp.Infrastructure` the same way `IHttpContextAccessor` is).

## Global Constraints

- Follow this repo's Clean Architecture layering: Domain <- Contracts <- Application <- Infrastructure <- Web. Do not add new cross-layer references.
- `Posts` is a flag-gated feature module (`Features:PostsEnabled`). Both new pages must resolve `IPostService` via `ServiceProvider.GetService<IPostService>()` (never direct `[Inject]`) and degrade to a 404 when the flag is off — mirroring `PostList.razor.cs`/`PostsController.cs`.
- No bUnit in this codebase. Razor components are verified by build + manual browser check only; do not attempt to add component tests.
- All user-facing strings go through `IStringLocalizer<SharedResource>` with keys added to **both** `SharedResource.resx` (es, default) and `SharedResource.en-US.resx`.
- Static SSR only for the two new pages — no `@rendermode` attribute, per the approved design (anonymous, cacheable, no interactivity needed). Do not use `MudTable`/`MudTablePager` (they require an interactive circuit); pagination must use plain `<a>` links with `[SupplyParameterFromQuery]`.
- After finishing all tasks: `dotnet build MSG.BlazorApp.slnx` then `dotnet test MSG.BlazorApp.slnx`, per this repo's CLAUDE.md rule. Report both results before considering the work done.
- Do not merge `feature/posts-manager` into `master` — the user has explicitly said not to.

---

### Task 1: Add `ActiveOnly` filtering to the paged posts query

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Posts/PagedPostRequest.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs:33-97` (`GetPagedAsync`)
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs`

**Interfaces:**
- Consumes: existing `PagedPostRequest` (`Page`, `PageSize`, `SortLabel`, `SortAscending`, `Search`), existing `IPostService.GetPagedAsync(PagedPostRequest, CancellationToken)`.
- Produces: `PagedPostRequest.ActiveOnly` (`bool`, default `false`) — later tasks (Task 7) set this to `true` from the public list page. Default `false` keeps the existing admin `PostList.razor` behavior unchanged.

- [ ] **Step 1: Write the failing tests**

Add to `tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs`, right after `GetPagedAsync_ProjectsFeaturedImageFromPrimaryMultimedia`:

```csharp
    [Fact]
    public async Task GetPagedAsync_ActiveOnly_ExcludesDraftAndArchivedPosts()
    {
        await SeedPostAsync(
            MakePost("Published Post", "published-post"),
            new Post { Title = "Draft Post", SeoUrl = "draft-post", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Draft },
            new Post { Title = "Archived Post", SeoUrl = "archived-post", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Archived });

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25, ActiveOnly = true });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Title == "Published Post");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnly_ExcludesPostsOutsideValidWindow()
    {
        var now = DateTime.UtcNow;
        await SeedPostAsync(
            MakePost("In Window", "in-window"),
            new Post { Title = "Future", SeoUrl = "future", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Published, ValidFrom = now.AddDays(5) },
            new Post { Title = "Expired", SeoUrl = "expired", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Published, ValidTo = now.AddDays(-5) });

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25, ActiveOnly = true });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Title == "In Window");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnlyFalse_StillIncludesDraftPosts()
    {
        await SeedPostAsync(new Post { Title = "Draft Post", SeoUrl = "draft-post-2", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Draft });

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25 });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Title == "Draft Post");
    }
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~PostServiceTests.GetPagedAsync_ActiveOnly"`
Expected: FAIL — `ActiveOnly` doesn't exist on `PagedPostRequest` yet (compile error), or (once added but unused) the two `ActiveOnly=true` tests fail because Draft/Archived/out-of-window posts are still returned.

- [ ] **Step 3: Add the `ActiveOnly` property**

In `src/MSG.BlazorApp.Contracts/Posts/PagedPostRequest.cs`, add the new property:

```csharp
namespace MSG.BlazorApp.Contracts.Posts;

public class PagedPostRequest
{
    public int Page { get; set; }
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
    public bool ActiveOnly { get; set; }
}
```

- [ ] **Step 4: Apply the filter in `PostService.GetPagedAsync`**

In `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs`, inside `GetPagedAsync`, add the filter right after the existing `Search` filter block (before the `query = request.SortLabel switch` line):

```csharp
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Title.ToLower().Contains(search));
            }

            if (request.ActiveOnly)
            {
                var activeNow = DateTime.UtcNow;
                query = query.Where(x => x.Status == PostStatus.Published
                    && (x.ValidFrom == null || x.ValidFrom <= activeNow)
                    && (x.ValidTo == null || x.ValidTo >= activeNow));
            }
```

Note: this duplicates the same condition already used further down to compute `IsCurrentlyActive` on the projected DTO — that's intentional (EF can't reuse a C# local in both a `Where` and a later `Select` cleanly across the same query in a way that's meaningfully simpler here), not a copy-paste mistake.

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~PostServiceTests.GetPagedAsync_ActiveOnly|FullyQualifiedName~PostServiceTests.GetPagedAsync_ReturnsPaged"`
Expected: PASS (all 4 tests — the 3 new ones plus the pre-existing `GetPagedAsync_ReturnsPaged` regression check).

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Posts/PagedPostRequest.cs src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs
git commit -m "feat: add ActiveOnly filter to Posts paged query"
```

---

### Task 2: Evict output cache tag on Post writes

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs` (constructor, `CreateAsync`, `UpdateAsync`, `DeleteAsync`)
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/Posts/InfrastructurePostsFeatureExtensions.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs`

**Interfaces:**
- Consumes: `Microsoft.AspNetCore.OutputCaching.IOutputCacheStore.EvictByTagAsync(string tag, CancellationToken ct)` — part of the ASP.NET Core shared framework, already transitively available in this project the same way `IHttpContextAccessor` is (see `CurrentUserService.cs`), no new package reference needed.
- Produces: every successful `PostService.CreateAsync`/`UpdateAsync`/`DeleteAsync` call now evicts the `"posts"` output-cache tag. Task 3 registers the actual `IOutputCacheStore` implementation and the cache policy that uses this tag.

- [ ] **Step 1: Write the failing tests**

Add to `tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs`. First add the mock field and update the constructor:

```csharp
public class PostServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly PostService _sut;
    private readonly Mock<ICurrentUserService> _currentUser;
    private readonly Mock<IPostTemplateRenderer> _renderer;
    private readonly Mock<IOutputCacheStore> _cacheStore;

    public PostServiceTests()
    {
        _currentUser = new Mock<ICurrentUserService>();
        _currentUser.Setup(s => s.UserId).Returns("test-user-id");
        _currentUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, _currentUser.Object);
        _renderer = new Mock<IPostTemplateRenderer>();
        _renderer.Setup(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<PostDetailDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string templateId, PostDetailDto post, CancellationToken _) => $"<rendered:{templateId}>{post.Title}</rendered>");
        _cacheStore = new Mock<IOutputCacheStore>();

        _sut = new PostService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, _renderer.Object, _cacheStore.Object, NullLogger<PostService>.Instance);
    }
```

Add `using Microsoft.AspNetCore.OutputCaching;` to the top of the test file's using block.

Then add the new tests, after `UpdateAsync_ClearingTemplate_NullsPreRenderedHtml`:

```csharp
    [Fact]
    public async Task CreateAsync_EvictsPostsCacheTag()
    {
        var request = new CreatePostRequest
        {
            Title = "Cache Evict Post",
            SeoUrl = "cache-evict-post",
            Author = "Ana",
            Language = "es"
        };

        await _sut.CreateAsync(request);

        _cacheStore.Verify(c => c.EvictByTagAsync("posts", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_EvictsPostsCacheTag()
    {
        var post = MakePost("To Update", "to-update-cache");
        await SeedPostAsync(post);

        await _sut.UpdateAsync(new UpdatePostRequest
        {
            Id = post.Id,
            Title = "Updated",
            SeoUrl = "to-update-cache",
            Author = "Ana",
            Language = "es"
        });

        _cacheStore.Verify(c => c.EvictByTagAsync("posts", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_EvictsPostsCacheTag()
    {
        var post = MakePost("To Delete", "to-delete-cache");
        await SeedPostAsync(post);

        await _sut.DeleteAsync(post.Id);

        _cacheStore.Verify(c => c.EvictByTagAsync("posts", It.IsAny<CancellationToken>()), Times.Once);
    }
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~PostServiceTests.CreateAsync_EvictsPostsCacheTag|FullyQualifiedName~PostServiceTests.UpdateAsync_EvictsPostsCacheTag|FullyQualifiedName~PostServiceTests.DeleteAsync_EvictsPostsCacheTag"`
Expected: FAIL — compile error (constructor signature mismatch) until Step 3 is done, then Moq verification failures (`Times.Once` but got 0 calls).

- [ ] **Step 3: Inject `IOutputCacheStore` and evict on writes**

In `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs`, add the using and constructor param:

```csharp
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public class PostService : IPostService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly IPostTemplateRenderer _templateRenderer;
    private readonly IOutputCacheStore _cacheStore;
    private readonly ILogger<PostService> _logger;

    public PostService(
        IDbContextFactory<AppDbContext> dbFactory,
        ICurrentUserService currentUser,
        IPostTemplateRenderer templateRenderer,
        IOutputCacheStore cacheStore,
        ILogger<PostService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _templateRenderer = templateRenderer;
        _cacheStore = cacheStore;
        _logger = logger;
    }
```

Then add an eviction call right before the `return ServiceResult...Ok(...)` line in each of the three write methods:

In `CreateAsync` (just before `return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(created));`):

```csharp
            var created = await db.Posts.AsNoTracking()
                .Include(x => x.Multimedia)
                .FirstAsync(x => x.Id == post.Id, ct);

            await _cacheStore.EvictByTagAsync("posts", ct);
            return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(created));
```

In `UpdateAsync` (just before `return ServiceResult.Ok();`):

```csharp
            await db.SaveChangesAsync(ct);
            await _cacheStore.EvictByTagAsync("posts", ct);
            return ServiceResult.Ok();
```

In `DeleteAsync` (just before `return ServiceResult.Ok();`):

```csharp
            db.Posts.Remove(post);
            await db.SaveChangesAsync(ct);
            await _cacheStore.EvictByTagAsync("posts", ct);
            return ServiceResult.Ok();
```

- [ ] **Step 4: Register output caching services in the Posts feature module**

In `src/MSG.BlazorApp.Infrastructure/Features/Posts/InfrastructurePostsFeatureExtensions.cs`, register `AddOutputCache()` so `IOutputCacheStore` resolves in every host that registers the Posts feature (both `MSG.BlazorApp.Web` and `MSG.BlazorApp.Api`):

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public static class InfrastructurePostsFeatureExtensions
{
    public static IServiceCollection AddPostsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PostTemplateSettings>(configuration.GetSection("Posts"));

        services.AddOutputCache();
        services.AddScoped<IPostService, PostService>();
        services.AddScoped<IPostMultimediaService, PostMultimediaService>();
        services.AddSingleton<IPostTemplateRenderer, PostTemplateRenderer>();
        services.AddScoped<IDocumentTextExtractor, DocumentTextExtractor>();

        return services;
    }
}
```

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~PostServiceTests"`
Expected: PASS — all `PostServiceTests` (existing + new), since the constructor and eviction calls are now in place.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs src/MSG.BlazorApp.Infrastructure/Features/Posts/InfrastructurePostsFeatureExtensions.cs tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs
git commit -m "feat: evict posts output-cache tag on create/update/delete"
```

---

### Task 3: Register and wire the `PostsPublic` output cache policy

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Web/Program.cs`
- Modify: `src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs`

**Interfaces:**
- Consumes: `Microsoft.AspNetCore.OutputCaching.OutputCachePolicyBuilder` (`.With`, `.Tag`, `.Expire`, `.VaryByValue`), `Microsoft.AspNetCore.Builder.OutputCacheApplicationBuilderExtensions.UseOutputCache`, `Microsoft.AspNetCore.Builder.OutputCacheConventionBuilderExtensions.CacheOutput`.
- Produces: a named `"PostsPublic"` output cache policy, active only for requests whose path starts with `/posts`, tagged `"posts"` (evicted by Task 2's `PostService` calls), varying by the `.AspNetCore.Culture` cookie so cached HTML doesn't leak one visitor's language to another.

No unit test for this task — it's ASP.NET Core pipeline wiring, verified by build + a manual HTTP check in Task 9.

- [ ] **Step 1: Register the `AddOutputCache` policy with the culture-aware, path-scoped rule**

In `src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs`, add the registration after the existing `builder.Services.AddMudExtensions();` line:

```csharp
        builder.Services.AddMudExtensions();

        builder.Services.AddOutputCache(options =>
        {
            options.AddPolicy("PostsPublic", policy => policy
                .With(ctx => ctx.HttpContext.Request.Path.StartsWithSegments("/posts"))
                .Tag("posts")
                .Expire(TimeSpan.FromMinutes(10))
                .VaryByValue(ctx => new KeyValuePair<string, string>(
                    "culture", ctx.Request.Cookies[".AspNetCore.Culture"] ?? "default")));
        });
```

Note: `.With(...)`'s predicate receives an `OutputCacheContext` (which exposes `.HttpContext`), but `.VaryByValue(...)`'s single-value overload receives `HttpContext` directly — confirmed against the installed .NET 10 SDK reference assembly (`Microsoft.AspNetCore.OutputCaching.xml`) during Task 3's implementation. Don't add `.HttpContext` inside the `VaryByValue` lambda.

- [ ] **Step 2: Add the output cache middleware**

In `src/MSG.BlazorApp.Web/Program.cs`, add `app.UseOutputCache();` after `app.UseAuthorization();` and before `app.UseHangfireDashboard(...)`:

```csharp
    app.UseHttpsRedirection();
    app.UseCorrelationId();
    app.UseStaticFiles();
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseOutputCache();
    app.UseHangfireDashboard("/jobs", new DashboardOptions
```

- [ ] **Step 3: Apply the policy to the Razor Components endpoint**

In `src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs`, chain `.CacheOutput("PostsPublic")` onto the existing `MapRazorComponents` call:

```csharp
        app.MapRazorComponents<MSG.BlazorApp.Web.Components.App>()
            .AddInteractiveServerRenderMode()
            .CacheOutput("PostsPublic");
        return app;
```

- [ ] **Step 4: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Web/Extensions/WebServiceExtensions.cs src/MSG.BlazorApp.Web/Program.cs src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs
git commit -m "feat: register PostsPublic output cache policy"
```

---

### Task 4: Add a minimal `PublicLayout` for anonymous pages

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Layout/PublicLayout.razor`

**Interfaces:**
- Produces: `PublicLayout` — applied via `@layout PublicLayout` by the two new pages in Tasks 7 and 8. Renders `@Body` inside a wide `MudContainer`, with a slim `MudAppBar` linking back to `/posts`. No sidebar, no user menu, no permission checks — mirrors `AuthLayout`'s simplicity, sized for content instead of a centered form.

No unit test — pure layout markup, verified by build + manual browser check in Task 9.

- [ ] **Step 1: Create the layout**

```razor
@* src/MSG.BlazorApp.Web/Components/Layout/PublicLayout.razor *@
@inherits LayoutComponentBase
@inject IStringLocalizer<SharedResource> L

<MudThemeProvider />

<MudLayout>
    <MudAppBar Elevation="1">
        <MudLink Href="/posts" Underline="Underline.None" Color="Color.Inherit">
            <MudText Typo="Typo.h6">@L["Posts.PublicListTitle"]</MudText>
        </MudLink>
    </MudAppBar>
    <MudMainContent>
        <MudContainer MaxWidth="MaxWidth.Large" Class="py-6">
            @Body
        </MudContainer>
    </MudMainContent>
</MudLayout>
```

- [ ] **Step 2: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors. (`Posts.PublicListTitle` is added in Task 6 — a missing resx key doesn't fail the build, it just renders the key name at runtime, so build success here doesn't depend on Task 6 being done first.)

- [ ] **Step 3: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Layout/PublicLayout.razor
git commit -m "feat: add minimal PublicLayout for anonymous Posts pages"
```

---

### Task 5: Add an opt-out `ShowActiveBadge` parameter to `PostViewer`

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor.cs`

**Interfaces:**
- Consumes: existing `PostViewer` (`Mode`, `ListItem`, `Detail` parameters) — unchanged.
- Produces: `PostViewer.ShowActiveBadge` (`bool`, default `true`). Task 7's public list sets this to `false`.

**Why this small change is in scope:** the public list (Task 7) reuses `PostViewer`'s `ArticleViewMode.Card` case as the approved design specifies. That case renders an "Active"/"Inactive" chip meant for the admin's own review — on the public list every post is always active (Task 1's `ActiveOnly` filter guarantees it), so the badge would be redundant on every single card. Rather than duplicate the whole Card markup into a new component, this adds one boolean parameter, defaulting to the current (admin) behavior unchanged.

No unit test — pure markup change, verified by build + manual check that the admin `PostList`/`PostEditor` preview (if any) still shows the badge by default.

- [ ] **Step 1: Add the parameter**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor.cs`:

```csharp
using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public enum ArticleViewMode { Card, ListItem, Detail }

public partial class PostViewer
{
    [Parameter] public ArticleViewMode Mode { get; set; } = ArticleViewMode.Card;
    [Parameter] public PostListItemDto? ListItem { get; set; }
    [Parameter] public PostDetailDto? Detail { get; set; }
    [Parameter] public bool ShowActiveBadge { get; set; } = true;
}
```

- [ ] **Step 2: Gate the chip in the Card case**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor`, wrap the existing chip:

```razor
                <div class="d-flex align-center gap-2 mt-2">
                    <MudText Typo="Typo.caption">@ListItem.Author</MudText>
                    <MudChip T="string" Size="Size.Small">@ListItem.Language</MudChip>
                    @if (ShowActiveBadge)
                    {
                        <MudChip T="string" Size="Size.Small" Color="@(ListItem.IsCurrentlyActive ? Color.Success : Color.Default)">
                            @(ListItem.IsCurrentlyActive ? "Active" : "Inactive")
                        </MudChip>
                    }
                </div>
```

- [ ] **Step 3: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor.cs
git commit -m "feat: add opt-out active badge to PostViewer Card mode"
```

---

### Task 6: Add localization keys for the public pages

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Produces: `Posts.PublicListTitle`, `Posts.PublicListEmpty`, `Posts.PublicReadMore`, `Posts.PublicPrevious`, `Posts.PublicNext`, `Posts.PublicNotFoundTitle`, `Posts.PublicNotFoundMessage` — consumed by Tasks 4, 7, and 8.

No test — resx changes are verified when the pages that use them render correctly in Task 9's manual check.

- [ ] **Step 1: Add the keys to the default (es) resource file**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, insert right after the existing `Posts.ImportUnsupportedFormat` entry (immediately before `PostMultimedia.FieldName`):

```xml
  <data name="Posts.PublicListTitle" xml:space="preserve">
    <value>Publicaciones</value>
  </data>
  <data name="Posts.PublicListEmpty" xml:space="preserve">
    <value>Todavía no hay publicaciones.</value>
  </data>
  <data name="Posts.PublicReadMore" xml:space="preserve">
    <value>Leer más</value>
  </data>
  <data name="Posts.PublicPrevious" xml:space="preserve">
    <value>Anterior</value>
  </data>
  <data name="Posts.PublicNext" xml:space="preserve">
    <value>Siguiente</value>
  </data>
  <data name="Posts.PublicNotFoundTitle" xml:space="preserve">
    <value>Publicación no encontrada</value>
  </data>
  <data name="Posts.PublicNotFoundMessage" xml:space="preserve">
    <value>La publicación que buscás no existe o ya no está disponible.</value>
  </data>
```

- [ ] **Step 2: Add the matching keys to the English resource file**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, insert at the same relative spot (after `Posts.ImportUnsupportedFormat`, before `PostMultimedia.FieldName`):

```xml
  <data name="Posts.PublicListTitle" xml:space="preserve">
    <value>Posts</value>
  </data>
  <data name="Posts.PublicListEmpty" xml:space="preserve">
    <value>No posts yet.</value>
  </data>
  <data name="Posts.PublicReadMore" xml:space="preserve">
    <value>Read more</value>
  </data>
  <data name="Posts.PublicPrevious" xml:space="preserve">
    <value>Previous</value>
  </data>
  <data name="Posts.PublicNext" xml:space="preserve">
    <value>Next</value>
  </data>
  <data name="Posts.PublicNotFoundTitle" xml:space="preserve">
    <value>Post not found</value>
  </data>
  <data name="Posts.PublicNotFoundMessage" xml:space="preserve">
    <value>The post you're looking for doesn't exist or is no longer available.</value>
  </data>
```

- [ ] **Step 3: Build to verify the resx files are well-formed**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors (a malformed resx fails the build's embedded-resource generation step).

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add localization keys for public Posts pages"
```

---

### Task 7: Build the public post list page (`/posts`)

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor.cs`

**Interfaces:**
- Consumes: `IPostService.GetPagedAsync(PagedPostRequest, CancellationToken)` (with `ActiveOnly = true`, from Task 1), `PostViewer` (`Mode="ArticleViewMode.Card"`, `ShowActiveBadge="false"`, from Task 5), `PublicLayout` (Task 4), resx keys from Task 6.
- Produces: the `/posts` route. No other task consumes this directly.

No automated test — Static SSR page, verified by build + manual browser check in Task 9 (including the feature-disabled 404 case).

- [ ] **Step 1: Create the code-behind**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PublicPostList
{
    private const int PageSize = 10;

    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;

    [CascadingParameter] private HttpContext? HttpCtx { get; set; }

    [SupplyParameterFromQuery] private int Page { get; set; }

    private PagedResultView? _result;
    private bool _featureDisabled;

    private bool HasPrevious => _result is not null && _result.Page > 0;
    private bool HasNext => _result is not null && (_result.Page + 1) * _result.PageSize < _result.TotalCount;

    protected override async Task OnInitializedAsync()
    {
        var postService = ServiceProvider.GetService<IPostService>();
        if (postService is null)
        {
            _featureDisabled = true;
            if (HttpCtx is not null) HttpCtx.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var page = Page < 0 ? 0 : Page;
        var result = await postService.GetPagedAsync(new PagedPostRequest
        {
            Page = page,
            PageSize = PageSize,
            ActiveOnly = true
        });

        _result = new PagedResultView
        {
            Items = result.Success ? result.Data!.Items : [],
            Page = page,
            PageSize = PageSize,
            TotalCount = result.Success ? result.Data!.TotalCount : 0
        };
    }

    private sealed class PagedResultView
    {
        public IReadOnlyList<PostListItemDto> Items { get; init; } = [];
        public int Page { get; init; }
        public int PageSize { get; init; }
        public int TotalCount { get; init; }
    }
}
```

- [ ] **Step 2: Create the page markup**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor *@
@page "/posts"
@layout PublicLayout
@using MSG.BlazorApp.Contracts.Posts
@inject IStringLocalizer<SharedResource> L

<AppPageTitle Title="@L["Posts.PublicListTitle"]" />

@if (_featureDisabled)
{
    <MudAlert Severity="Severity.Info">@L["Posts.FeatureDisabled"]</MudAlert>
}
else
{
    <MudText Typo="Typo.h3" Class="mb-6">@L["Posts.PublicListTitle"]</MudText>

    @if (_result is null || _result.Items.Count == 0)
    {
        <MudText Typo="Typo.body1">@L["Posts.PublicListEmpty"]</MudText>
    }
    else
    {
        <MudGrid>
            @foreach (var post in _result.Items)
            {
                <MudItem xs="12" sm="6" md="4">
                    <MudLink Href="@($"/posts/{post.SeoUrl}")" Underline="Underline.None" Color="Color.Inherit">
                        <PostViewer Mode="ArticleViewMode.Card" ListItem="post" ShowActiveBadge="false" />
                    </MudLink>
                </MudItem>
            }
        </MudGrid>

        <div class="d-flex justify-space-between align-center mt-6">
            @if (HasPrevious)
            {
                <MudButton Variant="Variant.Outlined" Href="@($"/posts?page={_result!.Page - 1}")">@L["Posts.PublicPrevious"]</MudButton>
            }
            else
            {
                <span></span>
            }
            @if (HasNext)
            {
                <MudButton Variant="Variant.Outlined" Href="@($"/posts?page={_result!.Page + 1}")">@L["Posts.PublicNext"]</MudButton>
            }
        </div>
    }
}
```

- [ ] **Step 3: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor.cs
git commit -m "feat: add public Posts list page at /posts"
```

---

### Task 8: Build the public post detail page (`/posts/{seoUrl}`)

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor.cs`

**Interfaces:**
- Consumes: `IPostService.GetBySeoUrlAsync(string, CancellationToken)` (existing, unchanged), `PostViewer` (`Mode="ArticleViewMode.Detail"`, which internally renders `SeoHead` — both existing, unchanged), `PublicLayout` (Task 4), resx keys from Task 6.
- Produces: the `/posts/{seoUrl}` route. No other task consumes this directly.

No automated test — Static SSR page, verified by build + manual browser check in Task 9 (found post, not-found slug, inactive post, feature-disabled — all four must return HTTP 404 for the three "not found" cases).

- [ ] **Step 1: Create the code-behind**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PublicPostDetail
{
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;

    [CascadingParameter] private HttpContext? HttpCtx { get; set; }

    [Parameter] public string SeoUrl { get; set; } = string.Empty;

    private PostDetailDto? _post;
    private bool _notFound;

    protected override async Task OnInitializedAsync()
    {
        var postService = ServiceProvider.GetService<IPostService>();
        if (postService is null)
        {
            SetNotFound();
            return;
        }

        var result = await postService.GetBySeoUrlAsync(SeoUrl);
        if (!result.Success || result.Data is null || !result.Data.IsCurrentlyActive)
        {
            SetNotFound();
            return;
        }

        _post = result.Data;
    }

    private void SetNotFound()
    {
        _notFound = true;
        if (HttpCtx is not null) HttpCtx.Response.StatusCode = StatusCodes.Status404NotFound;
    }
}
```

- [ ] **Step 2: Create the page markup**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor *@
@page "/posts/{SeoUrl}"
@layout PublicLayout
@inject IStringLocalizer<SharedResource> L

@if (_notFound)
{
    <AppPageTitle Title="@L["Posts.PublicNotFoundTitle"]" />
    <MudText Typo="Typo.h4" Class="mb-2">@L["Posts.PublicNotFoundTitle"]</MudText>
    <MudText Typo="Typo.body1">@L["Posts.PublicNotFoundMessage"]</MudText>
}
else if (_post is not null)
{
    <PostViewer Mode="ArticleViewMode.Detail" Detail="_post" />
}
```

- [ ] **Step 3: Build to verify it compiles**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor.cs
git commit -m "feat: add public Posts detail page at /posts/{seoUrl}"
```

---

### Task 9: Full verification pass

**Files:** none (verification only)

- [ ] **Step 1: Full build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors, 0 warnings introduced by this feature.

- [ ] **Step 2: Full test run**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass (the pre-existing suite plus the new `PostServiceTests` cases from Tasks 1 and 2).

- [ ] **Step 3: Manual verification checklist**

Start the app (`dotnet run --project src/MSG.BlazorApp.Web`) and, in a browser with no session/cookie (or an incognito window):

- [ ] `/posts` renders the list of only currently-active posts, newest first, using `PublicLayout` (no admin sidebar/nav visible).
- [ ] Clicking a post card navigates to `/posts/{seoUrl}` and renders the full content (Liquid-rendered HTML if the post has a template, or the raw rich-text content otherwise), plus multimedia, via the existing `PostViewer`/`SeoHead` components.
- [ ] View source on the detail page confirms `<meta name="description">`, `<link rel="canonical">`, and `og:*` tags from `SeoHead` are present.
- [ ] `/posts/does-not-exist-slug` returns HTTP 404 (check via browser dev tools Network tab, or `curl -I https://localhost:7138/posts/does-not-exist-slug`) and shows the "Post not found" message in `PublicLayout`.
- [ ] Edit a currently-active post's `Status` to `Draft` (or set a `ValidTo` in the past) in the admin editor at `/content/posts` — reload `/posts` and confirm the post disappears from the list within the next request (output cache eviction took effect immediately, not after the 10-minute expiry).
- [ ] Switch culture (via the existing culture switcher used elsewhere in the app) and reload `/posts` — confirm the page chrome (e.g. `Posts.PublicListTitle`) reflects the new language rather than a stale cached response in the previous language.
- [ ] Temporarily set `Features:PostsEnabled` to `false` in `appsettings.Development.json`, restart, and confirm both `/posts` and `/posts/{any-slug}` return 404. Revert the setting afterward.
- [ ] Load `/posts` twice in a row and confirm (via response timing or a temporary log statement) the second request is served from cache rather than re-querying the database — remove any temporary diagnostic code before finishing.

- [ ] **Step 4: Report results**

Report the build result, test result (pass/fail counts), and the outcome of each manual checklist item to the user before considering the feature complete.

---

## Post-verification amendment (added after live Task 9 verification found a plan defect)

Task 9's live curl-based verification found that the plan's "Static SSR, no `@rendermode`" premise for Tasks 7-8 does not actually hold in this app: `src/MSG.BlazorApp.Web/Components/App.razor:10,13` sets a **global** `@rendermode="new InteractiveServerRenderMode(prerender: false)"` on `<HeadOutlet>` and `<Routes>` — contradicting this repo's own CLAUDE.md rule ("No global render mode — per-page `@rendermode`"). Every existing page masks this by declaring its own per-page `@rendermode` (confirmed via `grep -rl '^@page' --include="*.razor"` cross-checked against `@rendermode` presence — only the pre-existing `Error.razor` and the two new Posts pages lack one). Because the two new Posts pages intentionally have no `@rendermode` of their own, they inherit the root's `prerender: false` instead of genuine static rendering, which means:
1. `/posts/{bad-slug}` returns HTTP 200, not 404 — the 404-setting code in `PublicPostList.razor.cs`/`PublicPostDetail.razor.cs` runs later, over the SignalR circuit, after the real HTTP response has already shipped.
2. `SeoHead`'s meta tags likely never reach real crawlers for the same reason.
3. Output caching never engages — every Razor Components response carries a fresh antiforgery `Set-Cookie` header (from this app's global `app.UseAntiforgery()`), and ASP.NET Core's output cache refuses to store any response containing `Set-Cookie`.

User decision: remove the global `@rendermode` from `App.razor` (confirmed safe — every other page already overrides it with its own), then re-verify. If the antiforgery cookie still blocks caching after that fix, suppress antiforgery cookie issuance for just the two `/posts` routes (they are pure anonymous GET content with no forms, so antiforgery protection serves no purpose on them).

### Task 10: Remove the global render mode from `App.razor`

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/App.razor`

**Interfaces:**
- Consumes: nothing new.
- Produces: `PublicPostList`/`PublicPostDetail` (Tasks 7-8) become genuinely Static SSR, since they no longer inherit an ancestor-imposed interactive render mode. Every other existing page is unaffected because each already declares its own `@rendermode`.

No automated test — this is a global rendering-pipeline change verified by (a) a full build + full test suite pass (regression safety net across the whole app), and (b) a live re-run of Task 9's curl checks against `/posts` and `/posts/{bad-slug}`, plus a curl sanity check against one unrelated existing page (e.g. `/login`) to confirm it still returns 200 and still behaves as an interactive page (since it declares its own `@rendermode`).

- [ ] **Step 1: Remove the global `@rendermode` attributes**

In `src/MSG.BlazorApp.Web/Components/App.razor`, remove the `@rendermode` attribute from both `<HeadOutlet>` and `<Routes>`:

```razor
    <HeadOutlet />
</head>
<body>
    <Routes />
```

(Everything else in the file — the `<head>` links, scripts, `blazor-error-ui` div — stays exactly as-is.)

- [ ] **Step 2: Build and run the full test suite**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All 426 existing tests still pass (this change touches no C# logic, only a root-level Razor directive, so no test should be affected — a failure here would indicate some page unexpectedly depended on the global default).

- [ ] **Step 3: Live re-verification via curl**

Start the app (`dotnet run --project src/MSG.BlazorApp.Web --launch-profile http`), then:

1. `curl -s -D - -o /dev/null -w "HTTP_STATUS:%{http_code}\n" http://localhost:5138/posts/this-slug-does-not-exist-12345` — expect `HTTP_STATUS:404` (this was the broken case; confirm it's fixed).
2. `curl -s -o body.html http://localhost:5138/posts` then search `body.html` case-insensitively for the string "post" — expect at least one match now (the actual list markup, not just the empty bootstrap shell).
3. `curl -s -D - -o /dev/null http://localhost:5138/login` — expect `HTTP/1.1 200` still, confirming an existing interactive page is unaffected.
4. Re-run the three-consecutive-`GET /posts`-requests antiforgery-cookie check from Task 9: `curl -s -o /dev/null -D - http://localhost:5138/posts` three times in a row, and check whether a `Set-Cookie: .AspNetCore.Antiforgery...` header is still present on each response, and whether its value still differs every time. Record the outcome — this determines whether Task 11 (antiforgery suppression) is still needed.

Stop the dev server by its own PID only (never a broad "kill all dotnet" command) when done.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/App.razor
git commit -m "fix: remove global interactive rendermode so static-SSR pages work"
```

- [ ] **Step 5: Report the curl re-verification outcome**

In the task report, explicitly state: (a) does `/posts/{bad-slug}` now return 404, (b) does `/posts` body now contain real Posts markup, (c) is `/login` still unaffected, (d) is the antiforgery `Set-Cookie` header still present on `/posts` responses (this determines whether Task 11 below is still necessary).

---

### Task 11 (revised, 2nd correction): Strip the antiforgery Set-Cookie header on `/posts*` via `Response.OnStarting`

**Two prior attempts failed and were both reverted:**
1. `@attribute [RequireAntiforgeryToken(required: false)]` only relaxes POST-validation — Blazor's `AntiforgeryStateProvider` still primes a Set-Cookie on every SSR render regardless of it. Do not re-add it.
2. A `app.Use(async (context, next) => { await next(); ...Headers.Remove(...) })` middleware — removing headers AFTER `await next()` was too late: Blazor's SSR response is streamed, so headers had already committed to the wire by the time this code ran, throwing `InvalidOperationException: Headers are read-only, response has already started` on every request.

This revised approach uses `HttpResponse.OnStarting(callback)` — the standard ASP.NET Core mechanism for registering a callback that runs immediately before headers are flushed to the client (confirmed via official ASP.NET Core docs, including an example of this exact "conditionally remove a header for a specific path" scenario). Register the callback BEFORE calling `next()`, not after.

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Program.cs`

**Interfaces:**
- Consumes: nothing new (plain ASP.NET Core middleware via `app.Use(...)`).
- Produces: any response whose request path starts with `/posts` has its `Set-Cookie` header removed before output caching evaluates cacheability — unblocking the `PostsPublic` policy from Task 3, which otherwise refuses to store any response containing `Set-Cookie`.

**Why this is safe:** `/posts` and `/posts/{seoUrl}` are pure anonymous GET content pages with no forms and no state-changing actions — they have no legitimate use for an antiforgery cookie. The middleware is scoped by path prefix, so it has zero effect on any other route (admin pages, login, API) where antiforgery protection remains fully intact.

No automated test — verified by a live curl re-check (Step 3 below).

- [ ] **Step 1: Add the scoped Set-Cookie-stripping middleware**

In `src/MSG.BlazorApp.Web/Program.cs`, add this immediately after `app.UseAuthorization();` and BEFORE `app.UseOutputCache();` (order matters: the header must be stripped before the output cache middleware decides whether to store the response):

```csharp
    app.UseAuthorization();
    app.Use(async (context, next) =>
    {
        context.Response.OnStarting(() =>
        {
            if (context.Request.Path.StartsWithSegments("/posts"))
            {
                context.Response.Headers.Remove("Set-Cookie");
            }
            return Task.CompletedTask;
        });
        await next();
    });
    app.UseOutputCache();
```

- [ ] **Step 2: Build and run the full test suite**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds, 0 errors.

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All 426 existing tests still pass (this is a pipeline-only change, no C# logic elsewhere is touched).

- [ ] **Step 3: Live re-verification via curl**

Start the app (`dotnet run --project src/MSG.BlazorApp.Web --launch-profile http`), then:

1. Three consecutive `curl -s -o /dev/null -D - http://localhost:5138/posts` calls — expect NO `Set-Cookie` header on any of the three responses now.
2. `curl -s -D - -o /dev/null http://localhost:5138/login` — expect the `Set-Cookie: .AspNetCore.Antiforgery...` header to still be present (confirming the middleware is correctly scoped to `/posts*` only and does not affect other routes).
3. `curl -s -D - -o /dev/null http://localhost:5138/posts/this-slug-does-not-exist-12345` — expect HTTP 404 still (confirming Task 10's fix wasn't disturbed by this change).

Stop the dev server by its own PID only (never a broad "kill all dotnet" command) when done.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Program.cs
git commit -m "fix: strip antiforgery Set-Cookie on /posts routes to unblock output caching"
```

- [ ] **Step 5: Report the curl re-verification outcome**

State explicitly: (a) is `Set-Cookie` now absent on all three `/posts` requests, (b) is `Set-Cookie` still present on `/login` (proving correct scoping), (c) does `/posts/{bad-slug}` still return 404.

---

### Task 12: Final re-verification of the full Task 9 manual checklist

**Files:** none (verification only)

- [ ] **Step 1: Full build + full test run**

Run: `dotnet build MSG.BlazorApp.slnx` then `dotnet test MSG.BlazorApp.slnx`.
Expected: 0 errors, all tests passing.

- [ ] **Step 2: Re-run every item in Task 9's manual verification checklist**

All eight checklist items from Task 9, Step 3 — including the two that require a real browser (culture-switch, and the `Features:PostsEnabled=false` toggle, which Task 9's live-verification pass flagged as a likely-separate gap since `InfrastructurePostsFeatureExtensions.AddPostsFeature` registers `IPostService` unconditionally rather than behind the flag — verify this specifically and report whether it's a real gap needing its own fix, or whether some other mechanism already covers it).

- [ ] **Step 3: Report final results**

Report the full outcome of every checklist item, plus explicit confirmation of the three original findings from Task 9 (404 status, SEO tags, output caching) — state clearly whether each is now fixed, to the user before considering the feature complete.

---

## Second post-verification amendment (Task 12 found a real, separate flag-safety bug)

Task 12's live test of `Features:PostsEnabled=false` found the app crashes entirely at startup (`DI ValidateOnBuild` failure), not a graceful 404 as intended. Root cause: `ApplicationServiceExtensions.AddApplicationServices()` calls `services.AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>()` **unconditionally** — this blanket-scans the whole Application assembly and registers every `AbstractValidator<T>` it finds, including `CreatePostRequestValidator`/`UpdatePostRequestValidator` (both depend on `IPostService`), regardless of the flag. `InfrastructureServiceExtensions.AddInfrastructureServices` DOES correctly gate the call to `AddPostsFeature` (which registers `IPostService` itself) behind `Features:PostsEnabled` — but the two validators are registered by a completely separate, ungated call site, so disabling the flag leaves them registered with an unresolvable dependency. This predates the current 12-task plan (it's a defect in the original Posts Manager feature-module build), but was only discovered here. The user chose to fix it now, as part of this branch.

### Task 13: Gate the Posts validators behind the same feature flag as the rest of the module

**Files:**
- Modify: `src/MSG.BlazorApp.Application/Extensions/ApplicationServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/Posts/InfrastructurePostsFeatureExtensions.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/InfrastructurePostsFeatureExtensionsTests.cs`

**Interfaces:**
- Consumes: FluentValidation's `AddValidatorsFromAssemblyContaining<T>(ServiceLifetime, Func<AssemblyScanner.AssemblyScanResult, bool> filter)` overload (confirmed via FluentValidation's own docs — the `filter` predicate receives an `AssemblyScanResult` exposing `.ValidatorType`, and returning `false` excludes that validator from automatic registration).
- Produces: `CreatePostRequestValidator`/`UpdatePostRequestValidator` are excluded from the blanket assembly scan and instead registered explicitly inside `AddPostsFeature` — so they only exist in the container when `Features:PostsEnabled` is `true`, exactly like every other Posts service.

- [ ] **Step 1: Write the failing tests**

Add to `tests/MSG.BlazorApp.Tests/Features/Posts/InfrastructurePostsFeatureExtensionsTests.cs`, replacing the existing single test method with:

```csharp
    [Fact]
    public void AddPostsFeature_RegistersAllPostsServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        services.AddPostsFeature(configuration);

        // Asserts against the ServiceCollection's registrations rather than resolving from a built
        // ServiceProvider, because PostService also needs IDbContextFactory<AppDbContext> and
        // ICurrentUserService — dependencies this isolated unit test deliberately doesn't wire up.
        // Matches the existing InfrastructureLinkedInFeatureExtensionsTests convention.
        services.Should().Contain(d => d.ServiceType == typeof(IPostService));
        services.Should().Contain(d => d.ServiceType == typeof(IPostMultimediaService));
        services.Should().Contain(d => d.ServiceType == typeof(IPostTemplateRenderer));
        services.Should().Contain(d => d.ServiceType == typeof(IDocumentTextExtractor));
        services.Should().Contain(d => d.ServiceType == typeof(IValidator<CreatePostRequest>));
        services.Should().Contain(d => d.ServiceType == typeof(IValidator<UpdatePostRequest>));
    }

    [Fact]
    public void AddApplicationServices_DoesNotRegisterPostsValidators()
    {
        // Regression test for the Features:PostsEnabled=false startup-crash bug: the blanket
        // assembly-wide validator scan in ApplicationServiceExtensions must NOT pick up the
        // Posts validators, since they depend on IPostService, which is only registered when
        // the Posts feature flag is on. These two validators must come from AddPostsFeature
        // (see AddPostsFeature_RegistersAllPostsServices above), not from the blanket scan.
        var services = new ServiceCollection();

        services.AddApplicationServices();

        services.Should().NotContain(d => d.ServiceType == typeof(IValidator<CreatePostRequest>));
        services.Should().NotContain(d => d.ServiceType == typeof(IValidator<UpdatePostRequest>));
    }
```

Add these usings at the top of the file if not already present: `using FluentValidation;`, `using MSG.BlazorApp.Application.Extensions;`, `using MSG.BlazorApp.Contracts.Posts;`.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~InfrastructurePostsFeatureExtensionsTests"`
Expected: FAIL — `AddPostsFeature_RegistersAllPostsServices` fails because the two `IValidator<...>` registrations aren't in `AddPostsFeature` yet; `AddApplicationServices_DoesNotRegisterPostsValidators` fails because the blanket scan still registers them.

- [ ] **Step 3: Exclude the two validators from the blanket scan**

In `src/MSG.BlazorApp.Application/Extensions/ApplicationServiceExtensions.cs`:

```csharp
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;

namespace MSG.BlazorApp.Application.Extensions;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>(
            ServiceLifetime.Scoped,
            filter => filter.ValidatorType != typeof(CreatePostRequestValidator)
                && filter.ValidatorType != typeof(UpdatePostRequestValidator));
        return services;
    }
}

public sealed class ApplicationAssemblyMarker { }
```

- [ ] **Step 4: Register the two validators explicitly inside `AddPostsFeature`**

In `src/MSG.BlazorApp.Infrastructure/Features/Posts/InfrastructurePostsFeatureExtensions.cs`:

```csharp
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public static class InfrastructurePostsFeatureExtensions
{
    public static IServiceCollection AddPostsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PostTemplateSettings>(configuration.GetSection("Posts"));

        services.AddOutputCache();
        services.AddScoped<IPostService, PostService>();
        services.AddScoped<IPostMultimediaService, PostMultimediaService>();
        services.AddSingleton<IPostTemplateRenderer, PostTemplateRenderer>();
        services.AddScoped<IDocumentTextExtractor, DocumentTextExtractor>();
        services.AddScoped<IValidator<CreatePostRequest>, CreatePostRequestValidator>();
        services.AddScoped<IValidator<UpdatePostRequest>, UpdatePostRequestValidator>();

        return services;
    }
}
```

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~InfrastructurePostsFeatureExtensionsTests"`
Expected: PASS — both tests.

- [ ] **Step 6: Full build, full test suite, and live re-verification of the crash**

Run: `dotnet build MSG.BlazorApp.slnx` then `dotnet test MSG.BlazorApp.slnx` — expect 0 errors, all tests passing (427 total: the 425 pre-existing minus the 1 replaced test, plus the 2 in this task — confirm the exact final count in your report rather than assuming it).

Then live-verify the actual bug is fixed: temporarily set `"Features": { "PostsEnabled": false }` in `src/MSG.BlazorApp.Web/appsettings.Development.json`, restart the app (`dotnet run --project src/MSG.BlazorApp.Web --launch-profile http`), and confirm:
1. The app starts successfully now (no `ValidateOnBuild` crash).
2. `curl -I http://localhost:5138/posts` returns 404 (not 200) — the feature is now genuinely off.
3. Revert the appsettings change back to `true`, restart, and confirm `curl -I http://localhost:5138/posts` returns 200 again.

Stop the dev server by its own PID only (never a broad "kill all dotnet" command).

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Application/Extensions/ApplicationServiceExtensions.cs src/MSG.BlazorApp.Infrastructure/Features/Posts/InfrastructurePostsFeatureExtensions.cs tests/MSG.BlazorApp.Tests/Features/Posts/InfrastructurePostsFeatureExtensionsTests.cs
git commit -m "fix: gate Posts validators behind Features:PostsEnabled to prevent startup crash when disabled"
```
