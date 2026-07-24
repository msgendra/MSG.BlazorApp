# Posts Manager Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the Posts Manager feature — CRUD-managed content entries with SEO metadata, validity scheduling, multimedia galleries, Word/PDF text import, and Fluid/Liquid layout rendering pre-computed on save — end to end across Domain, Contracts, Application, Infrastructure, Web, and Api, as an **isolated, removable feature module** matching the LinkedIn integration's convention.

**Architecture:** Follows this codebase's existing Clean Architecture layering exactly (mirrors the Items Catalog feature for CRUD/multimedia patterns and the LinkedIn integration for feature-module isolation — see `.claude/memory/feature_module_removal_guide.md`). Reads are split structurally into `PostListItemDto` (feed/list, no heavy columns) and `PostDetailDto` (single-post, full payload) so list queries never select `ContentHtml`/`Seo`/`Multimedia`. Liquid rendering happens once, synchronously, inside `PostService.CreateAsync`/`UpdateAsync` — never on a read path.

**Tech Stack:** .NET 10, EF Core 10 + Npgsql, MudBlazor 9.7, FluentValidation, Fluid.Core 2.31 (already referenced), MudExRichTextEditor (new), DocumentFormat.OpenXml (new), PdfPig (new).

## Global Constraints

- Entity/feature naming is `Post` / `PostStatus` / `PostMultimedia` / `IPostTemplateRenderer` throughout — never `Article`.
- `Post.Id` is `Guid`; `PostMultimedia.Id` is `int` (matches `ItemMultimedia.Id`).
- **Feature-module folder convention** (mirrors the LinkedIn integration exactly — one isolated folder per layer, so the whole feature can be flag-disabled or fully deleted later):

  | Layer | Folder | Namespace |
  |---|---|---|
  | Domain | `Domain/Entities/Posts/` | `MSG.BlazorApp.Domain.Entities.Posts` |
  | Contracts | `Contracts/Posts/` (top level, no `Features/` segment) | `MSG.BlazorApp.Contracts.Posts` |
  | Application | `Application/Features/Posts/` (interfaces **and** validators — not the shared `Interfaces/`/`Validators/` folders) | `MSG.BlazorApp.Application.Features.Posts` |
  | Infrastructure | `Infrastructure/Features/Posts/` (services, renderer, extractor, settings — not `Services/`/`Settings/`) | `MSG.BlazorApp.Infrastructure.Features.Posts` |
  | Web | `Web/Components/Pages/Features/Posts/` (pages, `PostViewer`, `SeoHead` — not `Components/Shared/`) | `MSG.BlazorApp.Web.Components.Pages.Features.Posts` |
  | Api | `Api/Controllers/Features/Posts/` | `MSG.BlazorApp.Api.Controllers.Features.Posts` |
  | Tests | `tests/.../Features/Posts/` | `MSG.BlazorApp.Tests.Features.Posts` |

- **Feature flag:** `Features:PostsEnabled` in `appsettings.json`, gating one composition extension method `AddPostsFeature(configuration)` (mirrors `AddLinkedInFeature`) called from `InfrastructureServiceExtensions`, and one `PostsEnabled` bool property gating the nav entry in `NavMenu.razor.cs` (mirrors `LinkedInEnabled`).
- **Compile-time route caveat (same as LinkedIn):** Blazor `@page` routes and MVC controller routes exist regardless of the flag — only DI registration is gated. `PostList.razor.cs`/`PostEditor.razor.cs` inject `IServiceProvider` and resolve `IPostService` via `ServiceProvider.GetService<IPostService>()`, falling back to a "feature disabled" `MudAlert` when null (exact pattern: `Composer.razor.cs`). `PostsController` takes `IConfiguration` in its constructor and every action returns `NotFound()` first if `Features:PostsEnabled` is `false`.
- All service methods return `ServiceResult` / `ServiceResult<T>` — never throw to the UI layer.
- List/feed reads use `PostListItemDto` (no `ContentHtml`, no `Seo`, no `Multimedia` body) — enforced by the EF projection itself, not just convention.
- `PreRenderedLiquidHtml` is recomputed synchronously inside `CreateAsync`/`UpdateAsync` whenever `SelectedTemplateId` is set; nulled when cleared. No Hangfire job is involved.
- No automatic `PostStatus` transitions based on dates — `IsCurrentlyActive` is computed, not persisted, and is the only thing that gates visibility.
- `PostTemplateRenderer` mirrors `FluidEmailTemplateService`: parses the template fresh on every `RenderAsync` call, no manual cache layer — rendering only happens on save or an explicit preview click, never on a hot read path.
- Every service/validator/renderer/extractor/controller change ships with xUnit tests in `tests/MSG.BlazorApp.Tests/Features/Posts/`, using the existing `TestDbContextFactory`-in-`AppDbContext`-test pattern (see `ItemServiceTests.cs`) — never `Mock<IDbContextFactory<AppDbContext>>`.
- After all tasks: `dotnet build MSG.BlazorApp.slnx` and `dotnet test MSG.BlazorApp.slnx` must both pass before the feature is considered done (project rule in `CLAUDE.md`).
- Spec reference: `docs/superpowers/specs/2026-07-24-posts-manager-design.md`.

---

## Task 0: Create the feature branch — COMPLETE

Already done: branch `feature/posts-manager` exists and is checked out.

---

## Task 1: Domain entities — COMPLETE (restructured)

**Status:** Implemented and committed (`3f528fb`, then restructured into the feature-module folder in `40eff84`). Recorded here for reference — no further action needed.

**Files (final state):**
- `src/MSG.BlazorApp.Domain/Entities/Posts/PostStatus.cs`
- `src/MSG.BlazorApp.Domain/Entities/Posts/SeoMetadata.cs`
- `src/MSG.BlazorApp.Domain/Entities/Posts/Post.cs`
- `src/MSG.BlazorApp.Domain/Entities/Posts/PostMultimedia.cs`

All four types share namespace `MSG.BlazorApp.Domain.Entities.Posts` (matches how `LinkedInConnectionType`/`LinkedInPostStatus` sit beside their entities under `Domain/Entities/LinkedIn/`).

```csharp
// src/MSG.BlazorApp.Domain/Entities/Posts/PostStatus.cs
namespace MSG.BlazorApp.Domain.Entities.Posts;

public enum PostStatus { Draft, Published, Archived, Scheduled }
```

```csharp
// src/MSG.BlazorApp.Domain/Entities/Posts/SeoMetadata.cs
namespace MSG.BlazorApp.Domain.Entities.Posts;

public class SeoMetadata
{
    public string MetaTitle { get; set; } = string.Empty;
    public string MetaDescription { get; set; } = string.Empty;
    public string MetaKeywords { get; set; } = string.Empty;
    public string CanonicalUrl { get; set; } = string.Empty;
    public string OgImageUrl { get; set; } = string.Empty;
}
```

```csharp
// src/MSG.BlazorApp.Domain/Entities/Posts/Post.cs
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities.Posts;

public class Post : SoftDeletableEntity
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SeoUrl { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string ContentHtml { get; set; } = string.Empty;

    public PostStatus Status { get; set; } = PostStatus.Draft;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }

    public string Author { get; set; } = string.Empty;
    public string Language { get; set; } = "es";

    public SeoMetadata Seo { get; set; } = new();
    public string? SelectedTemplateId { get; set; }
    public string? PreRenderedLiquidHtml { get; set; }

    public ICollection<PostMultimedia> Multimedia { get; set; } = [];
}
```

```csharp
// src/MSG.BlazorApp.Domain/Entities/Posts/PostMultimedia.cs
using MSG.BlazorApp.Domain.Common;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Domain.Entities.Posts;

public class PostMultimedia : AuditableEntity
{
    public int Id { get; set; }
    public Guid PostId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string FileUrl { get; set; } = string.Empty;
    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }

    public Post Post { get; set; } = null!;
}
```

Note: `MediaType` stays in the shared `MSG.BlazorApp.Domain.Enums` namespace (`using MSG.BlazorApp.Domain.Enums;`) — it's cross-feature, also used by `ItemMultimedia`, so it does not move into the Posts feature folder.

---

## Task 2: Contracts — DTOs, requests, and AppFeatures

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/Posts/SeoMetadataDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/Posts/PostMultimediaDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/Posts/PostListItemDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/Posts/PostDetailDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/Posts/PagedPostRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Posts/CreatePostRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Posts/UpdatePostRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Posts/AddPostMultimediaRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Posts/UpdatePostMultimediaRequest.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs`

**Interfaces:**
- Consumes: `MSG.BlazorApp.Contracts.Common.IMultimediaItem`, `ServiceResult<T>`, `PagedResult<T>`, `MSG.BlazorApp.Domain.Enums.MediaType` (existing), `MSG.BlazorApp.Domain.Entities.Posts.PostStatus` (Task 1).
- Produces: all types below — consumed by every later task. `Contracts/Posts/` sits at the top level of the Contracts project (no `Features/` segment), matching `Contracts/LinkedIn/` — Contracts is the one layer that doesn't nest under `Features/`.

- [ ] **Step 1: Write the DTOs**

```csharp
// src/MSG.BlazorApp.Contracts/Posts/SeoMetadataDto.cs
namespace MSG.BlazorApp.Contracts.Posts;

public class SeoMetadataDto
{
    public string MetaTitle { get; init; } = string.Empty;
    public string MetaDescription { get; init; } = string.Empty;
    public string MetaKeywords { get; init; } = string.Empty;
    public string CanonicalUrl { get; init; } = string.Empty;
    public string OgImageUrl { get; init; } = string.Empty;
}
```

```csharp
// src/MSG.BlazorApp.Contracts/Posts/PostMultimediaDto.cs
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Posts;

public class PostMultimediaDto : IMultimediaItem
{
    public int Id { get; init; }
    public Guid PostId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string FileUrl { get; init; } = string.Empty;
    public MediaType MediaType { get; init; }
    public int DisplayOrder { get; init; }
    public bool IsPrimary { get; init; }
}
```

```csharp
// src/MSG.BlazorApp.Contracts/Posts/PostListItemDto.cs
using MSG.BlazorApp.Domain.Entities.Posts;

namespace MSG.BlazorApp.Contracts.Posts;

public class PostListItemDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string SeoUrl { get; init; } = string.Empty;
    public string ShortDescription { get; init; } = string.Empty;
    public string? FeaturedImage { get; init; }
    public string Author { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
    public PostStatus Status { get; init; }
    public DateTime? ValidFrom { get; init; }
    public DateTime? ValidTo { get; init; }
    public bool IsCurrentlyActive { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
```

```csharp
// src/MSG.BlazorApp.Contracts/Posts/PostDetailDto.cs
using MSG.BlazorApp.Domain.Entities.Posts;

namespace MSG.BlazorApp.Contracts.Posts;

public class PostDetailDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string SeoUrl { get; init; } = string.Empty;
    public string ShortDescription { get; init; } = string.Empty;
    public string ContentHtml { get; init; } = string.Empty;
    public string? PreRenderedLiquidHtml { get; init; }
    public string? SelectedTemplateId { get; init; }
    public PostStatus Status { get; init; }
    public DateTime? ValidFrom { get; init; }
    public DateTime? ValidTo { get; init; }
    public bool IsCurrentlyActive { get; init; }
    public string Author { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
    public SeoMetadataDto Seo { get; init; } = new();
    public IReadOnlyList<PostMultimediaDto> Multimedia { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
```

```csharp
// src/MSG.BlazorApp.Contracts/Posts/PagedPostRequest.cs
namespace MSG.BlazorApp.Contracts.Posts;

public class PagedPostRequest
{
    public int Page { get; set; }
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
}
```

```csharp
// src/MSG.BlazorApp.Contracts/Posts/CreatePostRequest.cs
using System.ComponentModel.DataAnnotations;
using MSG.BlazorApp.Domain.Entities.Posts;

namespace MSG.BlazorApp.Contracts.Posts;

public class CreatePostRequest
{
    [Display(Name = "Posts.FieldTitle")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Posts.FieldSeoUrl")]
    public string SeoUrl { get; set; } = string.Empty;

    [Display(Name = "Posts.FieldShortDescription")]
    public string ShortDescription { get; set; } = string.Empty;

    public string ContentHtml { get; set; } = string.Empty;

    public PostStatus Status { get; set; } = PostStatus.Draft;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }

    [Display(Name = "Posts.FieldAuthor")]
    public string Author { get; set; } = string.Empty;

    [Display(Name = "Posts.FieldLanguage")]
    public string Language { get; set; } = "es";

    public string? SelectedTemplateId { get; set; }

    public string MetaTitle { get; set; } = string.Empty;
    public string MetaDescription { get; set; } = string.Empty;
    public string MetaKeywords { get; set; } = string.Empty;
    public string CanonicalUrl { get; set; } = string.Empty;
    public string OgImageUrl { get; set; } = string.Empty;
}
```

```csharp
// src/MSG.BlazorApp.Contracts/Posts/UpdatePostRequest.cs
using System.ComponentModel.DataAnnotations;
using MSG.BlazorApp.Domain.Entities.Posts;

namespace MSG.BlazorApp.Contracts.Posts;

public class UpdatePostRequest
{
    public Guid Id { get; set; }

    [Display(Name = "Posts.FieldTitle")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Posts.FieldSeoUrl")]
    public string SeoUrl { get; set; } = string.Empty;

    [Display(Name = "Posts.FieldShortDescription")]
    public string ShortDescription { get; set; } = string.Empty;

    public string ContentHtml { get; set; } = string.Empty;

    public PostStatus Status { get; set; } = PostStatus.Draft;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }

    [Display(Name = "Posts.FieldAuthor")]
    public string Author { get; set; } = string.Empty;

    [Display(Name = "Posts.FieldLanguage")]
    public string Language { get; set; } = "es";

    public string? SelectedTemplateId { get; set; }

    public string MetaTitle { get; set; } = string.Empty;
    public string MetaDescription { get; set; } = string.Empty;
    public string MetaKeywords { get; set; } = string.Empty;
    public string CanonicalUrl { get; set; } = string.Empty;
    public string OgImageUrl { get; set; } = string.Empty;
}
```

```csharp
// src/MSG.BlazorApp.Contracts/Posts/AddPostMultimediaRequest.cs
using System.ComponentModel.DataAnnotations;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Posts;

public class AddPostMultimediaRequest
{
    public Guid PostId { get; set; }

    [Display(Name = "PostMultimedia.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "PostMultimedia.FieldDescription")]
    public string? Description { get; set; }

    [Display(Name = "PostMultimedia.FieldFileUrl")]
    public string FileUrl { get; set; } = string.Empty;

    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
}
```

```csharp
// src/MSG.BlazorApp.Contracts/Posts/UpdatePostMultimediaRequest.cs
using System.ComponentModel.DataAnnotations;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Posts;

public class UpdatePostMultimediaRequest
{
    public int Id { get; set; }

    [Display(Name = "PostMultimedia.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "PostMultimedia.FieldDescription")]
    public string? Description { get; set; }

    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
}
```

- [ ] **Step 2: Add the `Posts` feature and `Content` group to `AppFeatures`**

Modify `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs` — add `public const string Posts = "Posts";` alongside the other feature constants, and add `["Content"] = [Posts]` to the `Groups` dictionary:

```csharp
namespace MSG.BlazorApp.Contracts.Permissions;

public static class AppFeatures
{
    public const string ItemCategories = "ItemCategories";
    public const string Items          = "Items";
    public const string Currencies     = "Currencies";
    public const string Languages      = "Languages";
    public const string Users          = "Users";
    public const string Roles          = "Roles";
    public const string AuditLog       = "AuditLog";
    public const string SystemLog = "SystemLog";
    public const string BackgroundJobs = "BackgroundJobs";
    public const string Countries = "Countries";
    public const string Provinces = "Provinces";
    public const string Cities = "Cities";
    public const string LinkedIn = "LinkedIn";
    public const string Posts = "Posts";

    public static class Actions
    {
        public const string View   = "View";
        public const string Add    = "Add";
        public const string Edit   = "Edit";
        public const string Delete = "Delete";

        public static readonly IReadOnlyList<string> All = [View, Add, Edit, Delete];
    }

    public static readonly IReadOnlyDictionary<string, string[]> Groups =
        new Dictionary<string, string[]>
        {
            ["Catalog"] = [ItemCategories, Items],
            ["Georeferences"] = [Countries, Provinces, Cities],
            ["Admin"]   = [Users, Roles, Currencies, Languages, AuditLog, SystemLog, BackgroundJobs],
            ["Social"] = [LinkedIn],
            ["Content"] = [Posts]
        };

    public static readonly IReadOnlyList<string> All =
        Groups.Values.SelectMany(v => v).ToList();

    public static string Permission(string feature, string action) => $"{feature}.{action}";
}
```

- [ ] **Step 3: Build to verify**

```bash
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.`

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Posts src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs
git commit -m "feat: add Post DTOs, requests, and Content permission group"
```

---

## Task 3: EF configuration and migration

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`

**Interfaces:**
- Consumes: `Post`, `PostMultimedia` (Task 1, namespace `MSG.BlazorApp.Domain.Entities.Posts`).
- Produces: `AppDbContext.Posts`, `AppDbContext.PostMultimedia` `DbSet`s — consumed by every service task below.

- [ ] **Step 1: Add the new `using`, `DbSet`s, and `OnModelCreating` configuration**

Add this `using` near the top of `AppDbContext.cs`, alongside the other `using MSG.BlazorApp.Domain.Entities.*;` lines (e.g. next to `using MSG.BlazorApp.Domain.Entities.LinkedIn;`):

```csharp
using MSG.BlazorApp.Domain.Entities.Posts;
```

This is required because `Post`/`PostMultimedia` live in the `.Posts` sub-namespace, not the shared `MSG.BlazorApp.Domain.Entities` namespace the existing `using MSG.BlazorApp.Domain.Entities;` already covers.

Add these two lines after the `LinkedInCredentials` `DbSet` (or any convenient spot among the other `DbSet`s):

```csharp
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostMultimedia> PostMultimedia => Set<PostMultimedia>();
```

Add this block inside `OnModelCreating`, after the `LinkedInCredential` configuration block (or any convenient spot before the `foreach (var entityType in builder.Model.GetEntityTypes())` loop at the end):

```csharp
        builder.Entity<Post>(e =>
        {
            e.ToTable("Posts");
            e.Property(p => p.Title).HasMaxLength(300).IsRequired();
            e.Property(p => p.SeoUrl).HasMaxLength(300).IsRequired();
            e.Property(p => p.ShortDescription).HasMaxLength(1000);
            e.Property(p => p.Author).HasMaxLength(200);
            e.Property(p => p.Language).HasMaxLength(10).IsRequired();
            e.Property(p => p.Status).HasConversion<string>();
            e.HasIndex(p => p.SeoUrl).IsUnique();
            e.OwnsOne(p => p.Seo, seo =>
            {
                seo.Property(s => s.MetaTitle).HasMaxLength(300);
                seo.Property(s => s.MetaDescription).HasMaxLength(500);
                seo.Property(s => s.MetaKeywords).HasMaxLength(500);
                seo.Property(s => s.CanonicalUrl).HasMaxLength(500);
                seo.Property(s => s.OgImageUrl).HasMaxLength(500);
            });
        });

        builder.Entity<PostMultimedia>(e =>
        {
            e.ToTable("PostMultimedia");
            e.Property(m => m.Name).HasMaxLength(200).IsRequired();
            e.Property(m => m.FileUrl).HasMaxLength(500).IsRequired();
            e.Property(m => m.MediaType).HasConversion<string>();
            e.HasOne(m => m.Post)
                .WithMany(p => p.Multimedia)
                .HasForeignKey(m => m.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(m => !m.Post.IsDeleted);
        });
```

- [ ] **Step 2: Generate the EF migration**

```bash
dotnet ef migrations add AddPostsFeature --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

Expected: a new file pair under `src/MSG.BlazorApp.Infrastructure/Migrations/` (e.g. `<timestamp>_AddPostsFeature.cs` and `.Designer.cs`), and `AppDbContextModelSnapshot.cs` updated. Verify the generated migration creates `Posts` (with `Seo_MetaTitle` etc. owned-type columns) and `PostMultimedia` tables, plus the unique index on `SeoUrl`.

- [ ] **Step 3: Apply the migration to the local database**

```bash
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

Expected: `Done.` with no errors.

- [ ] **Step 4: Build to verify**

```bash
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.`

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs src/MSG.BlazorApp.Infrastructure/Migrations
git commit -m "feat: add Posts EF configuration and migration"
```

---

## Task 4: Application interfaces

**Files:**
- Create: `src/MSG.BlazorApp.Application/Features/Posts/IPostService.cs`
- Create: `src/MSG.BlazorApp.Application/Features/Posts/IPostMultimediaService.cs`
- Create: `src/MSG.BlazorApp.Application/Features/Posts/IPostTemplateRenderer.cs`
- Create: `src/MSG.BlazorApp.Application/Features/Posts/IDocumentTextExtractor.cs`

**Interfaces:**
- Consumes: `PostListItemDto`, `PostDetailDto`, `PagedPostRequest`, `CreatePostRequest`, `UpdatePostRequest`, `PostMultimediaDto`, `AddPostMultimediaRequest`, `UpdatePostMultimediaRequest` (Task 2); `ServiceResult`, `ServiceResult<T>`, `PagedResult<T>` (existing).
- Produces: the four interfaces below, namespace `MSG.BlazorApp.Application.Features.Posts` (matches `ILinkedInPostService`'s namespace `MSG.BlazorApp.Application.Features.LinkedIn`) — implemented by Tasks 6, 7, 9, 8 respectively, and consumed by the Web/Api layers.

- [ ] **Step 1: Write the interfaces**

```csharp
// src/MSG.BlazorApp.Application/Features/Posts/IPostService.cs
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Application.Features.Posts;

public interface IPostService
{
    Task<ServiceResult<PagedResult<PostListItemDto>>> GetPagedAsync(PagedPostRequest request, CancellationToken ct = default);
    Task<ServiceResult<PostDetailDto>> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResult<PostDetailDto>> GetBySeoUrlAsync(string seoUrl, CancellationToken ct = default);
    Task<ServiceResult<PostDetailDto>> CreateAsync(CreatePostRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdatePostRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<bool> SeoUrlExistsAsync(string seoUrl, Guid? excludeId = null, CancellationToken ct = default);
}
```

```csharp
// src/MSG.BlazorApp.Application/Features/Posts/IPostMultimediaService.cs
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Application.Features.Posts;

public interface IPostMultimediaService
{
    Task<ServiceResult<string>> SaveFileAsync(Stream stream, string fileName, CancellationToken ct = default);
    Task<ServiceResult<PostMultimediaDto>> AddAsync(AddPostMultimediaRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdatePostMultimediaRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> SetPrimaryAsync(int multimediaId, Guid postId, CancellationToken ct = default);
}
```

```csharp
// src/MSG.BlazorApp.Application/Features/Posts/IPostTemplateRenderer.cs
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Application.Features.Posts;

public interface IPostTemplateRenderer
{
    IReadOnlyList<string> GetAvailableTemplateIds();
    Task<string> RenderAsync(string templateId, PostDetailDto post, CancellationToken ct = default);
}
```

```csharp
// src/MSG.BlazorApp.Application/Features/Posts/IDocumentTextExtractor.cs
namespace MSG.BlazorApp.Application.Features.Posts;

public interface IDocumentTextExtractor
{
    Task<string> ExtractPlainTextAsync(Stream fileStream, string fileName, CancellationToken ct = default);
}
```

- [ ] **Step 2: Build to verify**

```bash
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.`

- [ ] **Step 3: Commit**

```bash
git add src/MSG.BlazorApp.Application/Features/Posts
git commit -m "feat: add Post application service interfaces"
```

---

## Task 5: Post validators

**Files:**
- Create: `src/MSG.BlazorApp.Application/Features/Posts/CreatePostRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Features/Posts/UpdatePostRequestValidator.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/PostRequestValidatorTests.cs`

**Interfaces:**
- Consumes: `IPostService.SeoUrlExistsAsync` (Task 4 interface — mocked in tests, real implementation lands in Task 6).
- Produces: `CreatePostRequestValidator`, `UpdatePostRequestValidator` — consumed by the Blazored FluentValidation binding in `PostEditor.razor` (Task 14) and by `SharpGrip.FluentValidation.AutoValidation.Mvc` in the Api project (Task 12). These live in `Application/Features/Posts/` (not the shared `Validators/` folder) — LinkedIn's own retrospective in `.claude/memory/feature_module_removal_guide.md` flags validators-in-a-shared-folder as the one mistake that made its removal harder; Posts avoids repeating it.

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Features/Posts/PostRequestValidatorTests.cs
using FluentAssertions;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostRequestValidatorTests
{
    private readonly Mock<IPostService> _postService = new();
    private readonly Mock<IStringLocalizer<SharedResource>> _localizer = new();

    public PostRequestValidatorTests()
    {
        _localizer.Setup(l => l[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));
        _postService.Setup(s => s.SeoUrlExistsAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
    }

    private CreatePostRequestValidator CreateSut() => new(_localizer.Object, _postService.Object);
    private UpdatePostRequestValidator CreateUpdateSut() => new(_localizer.Object, _postService.Object);

    private static CreatePostRequest ValidCreateRequest() => new()
    {
        Title = "My Post",
        SeoUrl = "my-post",
        ShortDescription = "Summary",
        Author = "Ana",
        Language = "es"
    };

    [Fact]
    public async Task Create_Fails_WhenTitleEmpty()
    {
        var request = ValidCreateRequest();
        request.Title = string.Empty;

        var result = await CreateSut().TestValidateAsync(request);

        result.ShouldHaveValidationErrorFor(x => x.Title);
    }

    [Fact]
    public async Task Create_Fails_WhenSeoUrlEmpty()
    {
        var request = ValidCreateRequest();
        request.SeoUrl = string.Empty;

        var result = await CreateSut().TestValidateAsync(request);

        result.ShouldHaveValidationErrorFor(x => x.SeoUrl);
    }

    [Fact]
    public async Task Create_Fails_WhenSeoUrlAlreadyExists()
    {
        _postService.Setup(s => s.SeoUrlExistsAsync("my-post", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateSut().TestValidateAsync(ValidCreateRequest());

        result.ShouldHaveValidationErrorFor(x => x.SeoUrl);
    }

    [Fact]
    public async Task Create_Fails_WhenValidToBeforeValidFrom()
    {
        var request = ValidCreateRequest();
        request.ValidFrom = new DateTime(2026, 1, 10);
        request.ValidTo = new DateTime(2026, 1, 1);

        var result = await CreateSut().TestValidateAsync(request);

        result.ShouldHaveValidationErrorFor(x => x.ValidTo);
    }

    [Fact]
    public async Task Create_Succeeds_WhenValid()
    {
        var result = await CreateSut().TestValidateAsync(ValidCreateRequest());

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Fails_WhenSeoUrlAlreadyExistsOnAnotherPost()
    {
        var id = Guid.NewGuid();
        _postService.Setup(s => s.SeoUrlExistsAsync("my-post", id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var request = new UpdatePostRequest
        {
            Id = id,
            Title = "My Post",
            SeoUrl = "my-post",
            Author = "Ana",
            Language = "es"
        };

        var result = await CreateUpdateSut().TestValidateAsync(request);

        result.ShouldHaveValidationErrorFor(x => x.SeoUrl);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostRequestValidatorTests
```

Expected: FAIL — `CreatePostRequestValidator`/`UpdatePostRequestValidator` do not exist yet.

- [ ] **Step 3: Write the validators**

```csharp
// src/MSG.BlazorApp.Application/Features/Posts/CreatePostRequestValidator.cs
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Application.Features.Posts;

public class CreatePostRequestValidator : AbstractValidator<CreatePostRequest>
{
    public CreatePostRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        IPostService postService)
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(x => x.SeoUrl)
            .NotEmpty()
            .MaximumLength(300)
            .Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$")
            .WithMessage(_ => localizer["Validation.SeoUrlInvalidFormat"]);

        RuleFor(x => x.SeoUrl)
            .MustAsync(async (seoUrl, ct) => !await postService.SeoUrlExistsAsync(seoUrl, ct: ct))
            .WithMessage(_ => localizer["Validation.PostSeoUrlAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.SeoUrl));

        RuleFor(x => x.ShortDescription)
            .MaximumLength(1000);

        RuleFor(x => x.Author)
            .MaximumLength(200);

        RuleFor(x => x.Language)
            .NotEmpty()
            .MaximumLength(10);

        RuleFor(x => x.ValidTo)
            .GreaterThanOrEqualTo(x => x.ValidFrom!.Value)
            .When(x => x.ValidFrom.HasValue && x.ValidTo.HasValue)
            .WithMessage(_ => localizer["Validation.ValidToBeforeValidFrom"]);
    }
}
```

```csharp
// src/MSG.BlazorApp.Application/Features/Posts/UpdatePostRequestValidator.cs
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Application.Features.Posts;

public class UpdatePostRequestValidator : AbstractValidator<UpdatePostRequest>
{
    public UpdatePostRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        IPostService postService)
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(x => x.SeoUrl)
            .NotEmpty()
            .MaximumLength(300)
            .Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$")
            .WithMessage(_ => localizer["Validation.SeoUrlInvalidFormat"]);

        RuleFor(x => x.SeoUrl)
            .MustAsync(async (request, seoUrl, ct) =>
                !await postService.SeoUrlExistsAsync(seoUrl, request.Id, ct))
            .WithMessage(_ => localizer["Validation.PostSeoUrlAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.SeoUrl));

        RuleFor(x => x.ShortDescription)
            .MaximumLength(1000);

        RuleFor(x => x.Author)
            .MaximumLength(200);

        RuleFor(x => x.Language)
            .NotEmpty()
            .MaximumLength(10);

        RuleFor(x => x.ValidTo)
            .GreaterThanOrEqualTo(x => x.ValidFrom!.Value)
            .When(x => x.ValidFrom.HasValue && x.ValidTo.HasValue)
            .WithMessage(_ => localizer["Validation.ValidToBeforeValidFrom"]);
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostRequestValidatorTests
```

Expected: PASS, all 7 tests.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Application/Features/Posts/CreatePostRequestValidator.cs src/MSG.BlazorApp.Application/Features/Posts/UpdatePostRequestValidator.cs tests/MSG.BlazorApp.Tests/Features/Posts/PostRequestValidatorTests.cs
git commit -m "feat: add Post request validators"
```

**Note:** three new resx keys are introduced here (`Validation.SeoUrlInvalidFormat`, `Validation.PostSeoUrlAlreadyExists`, `Validation.ValidToBeforeValidFrom`) — added in Task 17 along with the rest of the `Posts.*` keys. The validator compiles and tests pass before then because `IStringLocalizer`'s indexer falls back to the key itself when a resx entry is missing.

---

## Task 6: PostService (CRUD + list/detail projection)

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs`

**Interfaces:**
- Consumes: `IPostService` (Task 4), `Post`/`PostMultimedia` (Task 1, namespace `MSG.BlazorApp.Domain.Entities.Posts`), `AppDbContext.Posts`/`PostMultimedia` (Task 3), `ICurrentUserService`, `AppFeatures.Permission`/`AppFeatures.Posts` (Task 2), `ServiceExecution.LogAndFail`.
- Produces: `PostService` — registered in Task 11's `AddPostsFeature`, wrapped by `PostsController` in Task 12, and given a template-rendering hook in Task 10.

This task implements plain CRUD without template pre-rendering (that wiring is Task 10, kept separate so this task's tests aren't coupled to `IPostTemplateRenderer`).

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Domain.Enums;
using MSG.BlazorApp.Infrastructure.Features.Posts;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly PostService _sut;
    private readonly Mock<ICurrentUserService> _currentUser;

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
        _sut = new PostService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, NullLogger<PostService>.Instance);
    }

    public void Dispose() => _db.Dispose();

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }

    private async Task SeedPostAsync(params Post[] posts)
    {
        _db.Posts.AddRange(posts);
        await _db.SaveChangesAsync();
    }

    private static Post MakePost(string title, string seoUrl) => new()
    {
        Title = title,
        SeoUrl = seoUrl,
        ShortDescription = "Summary",
        ContentHtml = "<p>Body</p>",
        Author = "Ana",
        Language = "es",
        Status = PostStatus.Published
    };

    [Fact]
    public async Task GetPagedAsync_ReturnsPaged()
    {
        await SeedPostAsync(MakePost("Alpha", "alpha"), MakePost("Beta", "beta"), MakePost("Gamma", "gamma"));

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 2 });

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(3);
        result.Data.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetPagedAsync_FiltersByTitle()
    {
        await SeedPostAsync(MakePost("Widget Pro", "widget-pro"), MakePost("Other", "other"));

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25, Search = "widget" });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Title == "Widget Pro");
    }

    [Fact]
    public async Task GetPagedAsync_ProjectsFeaturedImageFromPrimaryMultimedia()
    {
        var post = MakePost("Img Post", "img-post");
        await SeedPostAsync(post);
        _db.PostMultimedia.AddRange(
            new PostMultimedia { PostId = post.Id, Name = "A", FileUrl = "/uploads/Posts/a.jpg", MediaType = MediaType.Image, DisplayOrder = 1, IsPrimary = false },
            new PostMultimedia { PostId = post.Id, Name = "B", FileUrl = "/uploads/Posts/b.jpg", MediaType = MediaType.Image, DisplayOrder = 0, IsPrimary = true });
        await _db.SaveChangesAsync();

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25 });

        result.Data!.Items.Single().FeaturedImage.Should().Be("/uploads/Posts/b.jpg");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsDetailDto()
    {
        var post = MakePost("My Post", "my-post");
        await SeedPostAsync(post);

        var result = await _sut.GetByIdAsync(post.Id);

        result.Success.Should().BeTrue();
        result.Data!.Title.Should().Be("My Post");
        result.Data.ContentHtml.Should().Be("<p>Body</p>");
    }

    [Fact]
    public async Task GetByIdAsync_NotFound_ReturnsFail()
    {
        var result = await _sut.GetByIdAsync(Guid.NewGuid());

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GetBySeoUrlAsync_ReturnsDetailDto()
    {
        await SeedPostAsync(MakePost("Slug Post", "slug-post"));

        var result = await _sut.GetBySeoUrlAsync("slug-post");

        result.Success.Should().BeTrue();
        result.Data!.SeoUrl.Should().Be("slug-post");
    }

    [Fact]
    public async Task CreateAsync_PersistsEntity()
    {
        var request = new CreatePostRequest
        {
            Title = "New Post",
            SeoUrl = "new-post",
            ShortDescription = "Summary",
            ContentHtml = "<p>Hi</p>",
            Author = "Ana",
            Language = "es"
        };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.Title.Should().Be("New Post");
        var saved = await _db.Posts.FirstOrDefaultAsync(x => x.SeoUrl == "new-post");
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task UpdateAsync_MutatesEntity()
    {
        var post = MakePost("Original", "original");
        await SeedPostAsync(post);

        var result = await _sut.UpdateAsync(new UpdatePostRequest
        {
            Id = post.Id,
            Title = "Updated",
            SeoUrl = "original",
            Author = "Ana",
            Language = "es"
        });

        result.Success.Should().BeTrue();
        var updated = await _db.Posts.AsNoTracking().FirstAsync(x => x.Id == post.Id);
        updated.Title.Should().Be("Updated");
    }

    [Fact]
    public async Task DeleteAsync_SoftDeletes()
    {
        var post = MakePost("ToDelete", "to-delete");
        await SeedPostAsync(post);

        var result = await _sut.DeleteAsync(post.Id);

        result.Success.Should().BeTrue();
        var deleted = await _db.Posts.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == post.Id);
        deleted.Should().NotBeNull();
        deleted!.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task SeoUrlExistsAsync_ReturnsTrueForDuplicate()
    {
        await SeedPostAsync(MakePost("Dup", "duplicate-slug"));

        var exists = await _sut.SeoUrlExistsAsync("duplicate-slug");

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task SeoUrlExistsAsync_ExcludesSelf()
    {
        var post = MakePost("Unique", "unique-slug");
        await SeedPostAsync(post);

        var exists = await _sut.SeoUrlExistsAsync("unique-slug", post.Id);

        exists.Should().BeFalse();
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostServiceTests
```

Expected: FAIL — `PostService` does not exist yet.

- [ ] **Step 3: Write `PostService`**

```csharp
// src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs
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
    private readonly ILogger<PostService> _logger;

    public PostService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<PostService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<PostListItemDto>>> GetPagedAsync(
        PagedPostRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.Posts.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Title.ToLower().Contains(search));
            }

            query = request.SortLabel switch
            {
                "Title" => request.SortAscending
                    ? query.OrderBy(x => x.Title)
                    : query.OrderByDescending(x => x.Title),
                "CreatedAt" => request.SortAscending
                    ? query.OrderBy(x => x.CreatedAt)
                    : query.OrderByDescending(x => x.CreatedAt),
                _ => query.OrderByDescending(x => x.CreatedAt)
            };

            var totalCount = await query.CountAsync(ct);
            var now = DateTime.UtcNow;
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .Select(x => new PostListItemDto
                {
                    Id = x.Id,
                    Title = x.Title,
                    SeoUrl = x.SeoUrl,
                    ShortDescription = x.ShortDescription,
                    FeaturedImage = x.Multimedia
                        .OrderByDescending(m => m.IsPrimary)
                        .ThenBy(m => m.DisplayOrder)
                        .Select(m => (string?)m.FileUrl)
                        .FirstOrDefault(),
                    Author = x.Author,
                    Language = x.Language,
                    Status = x.Status,
                    ValidFrom = x.ValidFrom,
                    ValidTo = x.ValidTo,
                    IsCurrentlyActive = x.Status == PostStatus.Published
                        && (x.ValidFrom == null || x.ValidFrom <= now)
                        && (x.ValidTo == null || x.ValidTo >= now),
                    CreatedAt = x.CreatedAt,
                    CreatedBy = x.CreatedBy
                })
                .ToListAsync(ct);

            return ServiceResult<PagedResult<PostListItemDto>>.Ok(new PagedResult<PostListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<PostListItemDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<PostDetailDto>> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = await db.Posts.AsNoTracking()
                .Include(x => x.Multimedia.OrderBy(m => m.DisplayOrder))
                .FirstOrDefaultAsync(x => x.Id == id, ct);

            if (post is null)
                return ServiceResult<PostDetailDto>.Fail("Post not found.");

            return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(post));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PostDetailDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<PostDetailDto>> GetBySeoUrlAsync(string seoUrl, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = await db.Posts.AsNoTracking()
                .Include(x => x.Multimedia.OrderBy(m => m.DisplayOrder))
                .FirstOrDefaultAsync(x => x.SeoUrl == seoUrl, ct);

            if (post is null)
                return ServiceResult<PostDetailDto>.Fail("Post not found.");

            return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(post));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PostDetailDto>(_logger, ex, nameof(GetBySeoUrlAsync)); }
    }

    public async Task<ServiceResult<PostDetailDto>> CreateAsync(CreatePostRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Posts, AppFeatures.Actions.Add)))
            return ServiceResult<PostDetailDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = new Post
            {
                Title = request.Title,
                SeoUrl = request.SeoUrl,
                ShortDescription = request.ShortDescription,
                ContentHtml = request.ContentHtml,
                Status = request.Status,
                ValidFrom = request.ValidFrom,
                ValidTo = request.ValidTo,
                Author = request.Author,
                Language = request.Language,
                SelectedTemplateId = request.SelectedTemplateId,
                Seo = new()
                {
                    MetaTitle = request.MetaTitle,
                    MetaDescription = request.MetaDescription,
                    MetaKeywords = request.MetaKeywords,
                    CanonicalUrl = request.CanonicalUrl,
                    OgImageUrl = request.OgImageUrl
                }
            };
            db.Posts.Add(post);
            await db.SaveChangesAsync(ct);

            var created = await db.Posts.AsNoTracking()
                .Include(x => x.Multimedia)
                .FirstAsync(x => x.Id == post.Id, ct);

            return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(created));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PostDetailDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdatePostRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Posts, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = await db.Posts.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (post is null)
                return ServiceResult.Fail("Post not found.");

            post.Title = request.Title;
            post.SeoUrl = request.SeoUrl;
            post.ShortDescription = request.ShortDescription;
            post.ContentHtml = request.ContentHtml;
            post.Status = request.Status;
            post.ValidFrom = request.ValidFrom;
            post.ValidTo = request.ValidTo;
            post.Author = request.Author;
            post.Language = request.Language;
            post.SelectedTemplateId = request.SelectedTemplateId;
            post.Seo.MetaTitle = request.MetaTitle;
            post.Seo.MetaDescription = request.MetaDescription;
            post.Seo.MetaKeywords = request.MetaKeywords;
            post.Seo.CanonicalUrl = request.CanonicalUrl;
            post.Seo.OgImageUrl = request.OgImageUrl;

            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Posts, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = await db.Posts.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (post is null)
                return ServiceResult.Fail("Post not found.");

            db.Posts.Remove(post);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<bool> SeoUrlExistsAsync(string seoUrl, Guid? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.Posts.AsNoTracking().Where(x => x.SeoUrl == seoUrl);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    private static PostDetailDto MapToDetailDto(Post x)
    {
        var now = DateTime.UtcNow;
        return new PostDetailDto
        {
            Id = x.Id,
            Title = x.Title,
            SeoUrl = x.SeoUrl,
            ShortDescription = x.ShortDescription,
            ContentHtml = x.ContentHtml,
            PreRenderedLiquidHtml = x.PreRenderedLiquidHtml,
            SelectedTemplateId = x.SelectedTemplateId,
            Status = x.Status,
            ValidFrom = x.ValidFrom,
            ValidTo = x.ValidTo,
            IsCurrentlyActive = x.Status == PostStatus.Published
                && (x.ValidFrom == null || x.ValidFrom <= now)
                && (x.ValidTo == null || x.ValidTo >= now),
            Author = x.Author,
            Language = x.Language,
            Seo = new SeoMetadataDto
            {
                MetaTitle = x.Seo.MetaTitle,
                MetaDescription = x.Seo.MetaDescription,
                MetaKeywords = x.Seo.MetaKeywords,
                CanonicalUrl = x.Seo.CanonicalUrl,
                OgImageUrl = x.Seo.OgImageUrl
            },
            Multimedia = x.Multimedia
                .OrderBy(m => m.DisplayOrder)
                .Select(m => new PostMultimediaDto
                {
                    Id = m.Id,
                    PostId = m.PostId,
                    Name = m.Name,
                    Description = m.Description,
                    FileUrl = m.FileUrl,
                    MediaType = m.MediaType,
                    DisplayOrder = m.DisplayOrder,
                    IsPrimary = m.IsPrimary
                })
                .ToList(),
            CreatedAt = x.CreatedAt,
            CreatedBy = x.CreatedBy
        };
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostServiceTests
```

Expected: PASS, all 11 tests.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs
git commit -m "feat: add PostService CRUD and list/detail projection"
```

---

## Task 7: PostMultimediaService

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostMultimediaService.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/PostMultimediaServiceTests.cs`

**Interfaces:**
- Consumes: `IPostMultimediaService` (Task 4), `PostMultimedia` (Task 1).
- Produces: `PostMultimediaService` — registered in Task 11's `AddPostsFeature`, used by `PostEditor.razor` (Task 15).

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Features/Posts/PostMultimediaServiceTests.cs
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Domain.Enums;
using MSG.BlazorApp.Infrastructure.Features.Posts;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostMultimediaServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly PostMultimediaService _sut;
    private readonly string _webRoot;
    private Guid _postId;

    public PostMultimediaServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);

        _webRoot = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_webRoot);
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(_webRoot);

        _sut = new PostMultimediaService(new TestDbContextFactory(options, currentUser.Object), env.Object, NullLogger<PostMultimediaService>.Instance);

        var post = new Post { Title = "Host Post", SeoUrl = "host-post", Author = "Ana", Language = "es" };
        _db.Posts.Add(post);
        _db.SaveChanges();
        _postId = post.Id;
    }

    public void Dispose()
    {
        _db.Dispose();
        Directory.Delete(_webRoot, recursive: true);
    }

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }

    [Fact]
    public async Task SaveFileAsync_WritesFileUnderPostsFolder()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await _sut.SaveFileAsync(stream, "photo.jpg");

        result.Success.Should().BeTrue();
        result.Data.Should().StartWith("/uploads/Posts/");
        File.Exists(Path.Combine(_webRoot, result.Data!.TrimStart('/'))).Should().BeTrue();
    }

    [Fact]
    public async Task AddAsync_PersistsMultimedia()
    {
        var result = await _sut.AddAsync(new AddPostMultimediaRequest
        {
            PostId = _postId,
            Name = "Cover",
            FileUrl = "/uploads/Posts/a.jpg",
            MediaType = MediaType.Image,
            IsPrimary = true
        });

        result.Success.Should().BeTrue();
        var saved = await _db.PostMultimedia.FirstOrDefaultAsync(x => x.Name == "Cover");
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task SetPrimaryAsync_ClearsSiblings()
    {
        _db.PostMultimedia.AddRange(
            new PostMultimedia { PostId = _postId, Name = "A", FileUrl = "/uploads/Posts/a.jpg", MediaType = MediaType.Image, IsPrimary = true },
            new PostMultimedia { PostId = _postId, Name = "B", FileUrl = "/uploads/Posts/b.jpg", MediaType = MediaType.Image, IsPrimary = false });
        await _db.SaveChangesAsync();
        var target = await _db.PostMultimedia.AsNoTracking().FirstAsync(x => x.Name == "B");

        var result = await _sut.SetPrimaryAsync(target.Id, _postId);

        result.Success.Should().BeTrue();
        var all = await _db.PostMultimedia.AsNoTracking().Where(x => x.PostId == _postId).ToListAsync();
        all.Single(x => x.Name == "A").IsPrimary.Should().BeFalse();
        all.Single(x => x.Name == "B").IsPrimary.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteAsync_RemovesEntity()
    {
        var media = new PostMultimedia { PostId = _postId, Name = "Del", FileUrl = "/uploads/Posts/del.jpg", MediaType = MediaType.Image };
        _db.PostMultimedia.Add(media);
        await _db.SaveChangesAsync();

        var result = await _sut.DeleteAsync(media.Id);

        result.Success.Should().BeTrue();
        (await _db.PostMultimedia.AsNoTracking().AnyAsync(x => x.Id == media.Id)).Should().BeFalse();
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostMultimediaServiceTests
```

Expected: FAIL — `PostMultimediaService` does not exist yet.

- [ ] **Step 3: Write `PostMultimediaService`**

```csharp
// src/MSG.BlazorApp.Infrastructure/Features/Posts/PostMultimediaService.cs
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public class PostMultimediaService : IPostMultimediaService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<PostMultimediaService> _logger;

    private const string UploadFolder = "Posts";

    public PostMultimediaService(IDbContextFactory<AppDbContext> dbFactory, IWebHostEnvironment env, ILogger<PostMultimediaService> logger)
    {
        _dbFactory = dbFactory;
        _env = env;
        _logger = logger;
    }

    public async Task<ServiceResult<string>> SaveFileAsync(Stream stream, string fileName, CancellationToken ct = default)
    {
        try
        {
            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", UploadFolder);
            Directory.CreateDirectory(uploadsDir);

            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext)) ext = ".bin";

            var savedFile = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(uploadsDir, savedFile);

            await using var fs = File.Create(fullPath);
            await stream.CopyToAsync(fs, ct);

            return ServiceResult<string>.Ok($"/uploads/{UploadFolder}/{savedFile}");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<string>(_logger, ex, nameof(SaveFileAsync)); }
    }

    public async Task<ServiceResult<PostMultimediaDto>> AddAsync(AddPostMultimediaRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var media = new PostMultimedia
            {
                PostId = request.PostId,
                Name = request.Name,
                Description = request.Description,
                FileUrl = request.FileUrl,
                MediaType = request.MediaType,
                DisplayOrder = request.DisplayOrder,
                IsPrimary = request.IsPrimary
            };
            db.PostMultimedia.Add(media);
            await db.SaveChangesAsync(ct);
            return ServiceResult<PostMultimediaDto>.Ok(MapToDto(media));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PostMultimediaDto>(_logger, ex, nameof(AddAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdatePostMultimediaRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var media = await db.PostMultimedia.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (media is null)
                return ServiceResult.Fail("Media not found.");

            media.Name = request.Name;
            media.Description = request.Description;
            media.MediaType = request.MediaType;
            media.DisplayOrder = request.DisplayOrder;
            media.IsPrimary = request.IsPrimary;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var media = await db.PostMultimedia.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (media is null)
                return ServiceResult.Fail("Media not found.");

            TryDeleteFile(media.FileUrl);
            db.PostMultimedia.Remove(media);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<ServiceResult> SetPrimaryAsync(int multimediaId, Guid postId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var mediaList = await db.PostMultimedia.Where(x => x.PostId == postId).ToListAsync(ct);
            foreach (var m in mediaList)
                m.IsPrimary = m.Id == multimediaId;

            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(SetPrimaryAsync)); }
    }

    private void TryDeleteFile(string? fileUrl)
    {
        if (string.IsNullOrEmpty(fileUrl)) return;
        var prefix = $"/uploads/{UploadFolder}/";
        if (!fileUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            var fullPath = Path.Combine(_env.WebRootPath, fileUrl.TrimStart('/'));
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
        catch { /* best-effort cleanup */ }
    }

    private static PostMultimediaDto MapToDto(PostMultimedia m) => new()
    {
        Id = m.Id,
        PostId = m.PostId,
        Name = m.Name,
        Description = m.Description,
        FileUrl = m.FileUrl,
        MediaType = m.MediaType,
        DisplayOrder = m.DisplayOrder,
        IsPrimary = m.IsPrimary
    };
}
```

- [ ] **Step 4: Run the tests to verify they pass**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostMultimediaServiceTests
```

Expected: PASS, all 4 tests.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/Posts/PostMultimediaService.cs tests/MSG.BlazorApp.Tests/Features/Posts/PostMultimediaServiceTests.cs
git commit -m "feat: add PostMultimediaService"
```

---

## Task 8: DocumentTextExtractor (Word/PDF)

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`
- Create: `src/MSG.BlazorApp.Infrastructure/Features/Posts/DocumentTextExtractor.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/DocumentTextExtractorTests.cs`

**Interfaces:**
- Consumes: `IDocumentTextExtractor` (Task 4).
- Produces: `DocumentTextExtractor` — registered in Task 11's `AddPostsFeature`, used by `PostEditor.razor`'s "Import Document" action (Task 15).

Test fixtures are built in-memory in the test's `[Fact]` methods (via `DocumentFormat.OpenXml`'s writer API for `.docx`, and `PdfPig`'s `PdfDocumentBuilder` for `.pdf`) rather than checked-in binary files — this avoids committing opaque binary fixtures and keeps the fixture content visible in the test itself.

- [ ] **Step 1: Add the new package references**

Add to `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`, inside the existing `<ItemGroup>` with the other `PackageReference` entries (alphabetical position, after `Fluid.Core`):

```xml
    <PackageReference Include="DocumentFormat.OpenXml" Version="3.3.0" />
```

And after `Npgsql.EntityFrameworkCore.PostgreSQL`:

```xml
    <PackageReference Include="PdfPig" Version="0.1.11" />
```

Run to fetch:

```bash
dotnet restore MSG.BlazorApp.slnx
```

Expected: restore succeeds (adjust version numbers to whatever `dotnet restore` resolves as latest-stable if these exact versions are unavailable).

- [ ] **Step 2: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Features/Posts/DocumentTextExtractorTests.cs
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using FluentAssertions;
using MSG.BlazorApp.Infrastructure.Features.Posts;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Writer;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class DocumentTextExtractorTests
{
    private readonly DocumentTextExtractor _sut = new();

    private static MemoryStream BuildDocx(params string[] paragraphs)
    {
        var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, autoSave: false))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = new Body();
            foreach (var text in paragraphs)
                body.AppendChild(new Paragraph(new Run(new Text(text))));
            mainPart.Document.AppendChild(body);
            mainPart.Document.Save();
        }
        ms.Position = 0;
        return ms;
    }

    private static MemoryStream BuildPdf(string text)
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(PageSize.A4);
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        page.AddText(text, 12, new UglyToad.PdfPig.Core.PdfPoint(25, 700), font);
        return new MemoryStream(builder.Build());
    }

    [Fact]
    public async Task ExtractPlainTextAsync_Docx_ExtractsAllParagraphs()
    {
        using var stream = BuildDocx("First paragraph.", "Second paragraph.");

        var result = await _sut.ExtractPlainTextAsync(stream, "sample.docx", CancellationToken.None);

        result.Should().Contain("First paragraph.");
        result.Should().Contain("Second paragraph.");
    }

    [Fact]
    public async Task ExtractPlainTextAsync_Pdf_ExtractsText()
    {
        using var stream = BuildPdf("Hello from PDF");

        var result = await _sut.ExtractPlainTextAsync(stream, "sample.pdf", CancellationToken.None);

        result.Should().Contain("Hello from PDF");
    }

    [Fact]
    public async Task ExtractPlainTextAsync_UnsupportedExtension_Throws()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var act = async () => await _sut.ExtractPlainTextAsync(stream, "sample.txt", CancellationToken.None);

        await act.Should().ThrowAsync<NotSupportedException>();
    }
}
```

- [ ] **Step 3: Run the tests to verify they fail**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~DocumentTextExtractorTests
```

Expected: FAIL — `DocumentTextExtractor` does not exist yet.

- [ ] **Step 4: Write `DocumentTextExtractor`**

```csharp
// src/MSG.BlazorApp.Infrastructure/Features/Posts/DocumentTextExtractor.cs
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using MSG.BlazorApp.Application.Features.Posts;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public class DocumentTextExtractor : IDocumentTextExtractor
{
    public Task<string> ExtractPlainTextAsync(Stream fileStream, string fileName, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".docx" => Task.FromResult(ExtractDocx(fileStream)),
            ".pdf" => Task.FromResult(ExtractPdf(fileStream)),
            _ => throw new NotSupportedException($"Unsupported document extension '{ext}'. Only .docx and .pdf are supported.")
        };
    }

    private static string ExtractDocx(Stream stream)
    {
        using var doc = WordprocessingDocument.Open(stream, isEditable: false);
        var body = doc.MainDocumentPart?.Document.Body
            ?? throw new InvalidOperationException("The .docx file has no document body.");

        var paragraphs = body.Elements<Paragraph>()
            .Select(p => p.InnerText)
            .Where(t => !string.IsNullOrWhiteSpace(t));

        return string.Join(Environment.NewLine + Environment.NewLine, paragraphs);
    }

    private static string ExtractPdf(Stream stream)
    {
        using var document = PdfDocument.Open(stream);
        var pages = document.GetPages()
            .Select(ContentOrderTextExtractor.GetText)
            .Where(t => !string.IsNullOrWhiteSpace(t));

        return string.Join(Environment.NewLine + Environment.NewLine, pages);
    }
}
```

- [ ] **Step 5: Run the tests to verify they pass**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~DocumentTextExtractorTests
```

Expected: PASS, all 3 tests.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj src/MSG.BlazorApp.Infrastructure/Features/Posts/DocumentTextExtractor.cs tests/MSG.BlazorApp.Tests/Features/Posts/DocumentTextExtractorTests.cs
git commit -m "feat: add Word/PDF document text extraction"
```

---

## Task 9: PostTemplateRenderer (Fluid) + sample templates

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateSettings.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateRenderer.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/Posts/default.liquid`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/PostTemplateRendererTests.cs`

**Interfaces:**
- Consumes: `IPostTemplateRenderer` (Task 4), `PostDetailDto` (Task 2), `Fluid.Core` (existing package).
- Produces: `PostTemplateRenderer` — registered in Task 11's `AddPostsFeature`, called from `PostService` in Task 10 and from `PostEditor.razor`'s live preview pane in Task 14.

Mirrors `FluidEmailTemplateService` exactly: parses the template fresh on every `RenderAsync` call (no manual cache layer) — this keeps the implementation consistent with the one Fluid-based renderer already in this codebase, and is safe because rendering here only ever happens on save (Task 10) or on an explicit preview click (Task 14), never on a hot read path.

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Features/Posts/PostTemplateRendererTests.cs
using FluentAssertions;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Infrastructure.Features.Posts;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostTemplateRendererTests : IDisposable
{
    private readonly string _tempDir;

    public PostTemplateRendererTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private PostTemplateRenderer CreateSut() =>
        new(Options.Create(new PostTemplateSettings { TemplatesPath = _tempDir }));

    private static PostDetailDto MakePost() => new()
    {
        Title = "My Title",
        Author = "Ana",
        ContentHtml = "<p>Body</p>",
        Multimedia =
        [
            new PostMultimediaDto { Name = "Cover", FileUrl = "/uploads/Posts/a.jpg", MediaType = MSG.BlazorApp.Domain.Enums.MediaType.Image }
        ]
    };

    [Fact]
    public void GetAvailableTemplateIds_ListsLiquidFilesWithoutExtension()
    {
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.title }}");
        File.WriteAllText(Path.Combine(_tempDir, "gallery.liquid"), "{{ post.title }}");

        var ids = CreateSut().GetAvailableTemplateIds();

        ids.Should().BeEquivalentTo(["default", "gallery"]);
    }

    [Fact]
    public async Task RenderAsync_RendersTitleAndAuthor()
    {
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"),
            "<h1>{{ post.title }}</h1><p>By {{ post.author }}</p>");

        var result = await CreateSut().RenderAsync("default", MakePost(), CancellationToken.None);

        result.Should().Contain("My Title");
        result.Should().Contain("By Ana");
    }

    [Fact]
    public async Task RenderAsync_RendersMultimediaLoop()
    {
        File.WriteAllText(Path.Combine(_tempDir, "gallery.liquid"),
            "{% for item in post.multimedia %}<img src=\"{{ item.url }}\" />{% endfor %}");

        var result = await CreateSut().RenderAsync("gallery", MakePost(), CancellationToken.None);

        result.Should().Contain("/uploads/Posts/a.jpg");
    }

    [Fact]
    public async Task RenderAsync_TemplateNotFound_Throws()
    {
        var act = async () => await CreateSut().RenderAsync("nonexistent", MakePost(), CancellationToken.None);

        await act.Should().ThrowAsync<FileNotFoundException>();
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostTemplateRendererTests
```

Expected: FAIL — `PostTemplateSettings`/`PostTemplateRenderer` do not exist yet.

- [ ] **Step 3: Write the settings class, the renderer, and the sample template**

```csharp
// src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateSettings.cs
namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public class PostTemplateSettings
{
    public string TemplatesPath { get; set; } = "Templates/Posts";
}
```

The `post.multimedia` loop needs a plain view-model shape (`url`, `title`, `type`) distinct from `PostMultimediaDto`, per the original template example (`{% if item.type == 'Image' %}`). Register that projection inline in the renderer:

```csharp
// src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateRenderer.cs
using System.Text.Encodings.Web;
using Fluid;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public class PostTemplateRenderer : IPostTemplateRenderer
{
    private readonly FluidParser _parser;
    private readonly TemplateOptions _templateOptions;
    private readonly IFileProvider _fileProvider;

    public PostTemplateRenderer(IOptions<PostTemplateSettings> settings)
    {
        var templatesPath = Path.IsPathRooted(settings.Value.TemplatesPath)
            ? settings.Value.TemplatesPath
            : Path.Combine(AppContext.BaseDirectory, settings.Value.TemplatesPath);

        Directory.CreateDirectory(templatesPath);

        _parser = new FluidParser();
        _fileProvider = new PhysicalFileProvider(templatesPath);
        _templateOptions = new TemplateOptions { FileProvider = _fileProvider };
        _templateOptions.MemberAccessStrategy.IgnoreCasing = true;
    }

    public IReadOnlyList<string> GetAvailableTemplateIds() =>
        _fileProvider.GetDirectoryContents("")
            .Where(f => !f.IsDirectory && f.Name.EndsWith(".liquid", StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Name[..^".liquid".Length])
            .OrderBy(id => id)
            .ToList();

    public async Task<string> RenderAsync(string templateId, PostDetailDto post, CancellationToken ct = default)
    {
        var fileName = $"{templateId}.liquid";
        var fileInfo = _fileProvider.GetFileInfo(fileName);
        if (!fileInfo.Exists)
            throw new FileNotFoundException($"Post template '{fileName}' not found.");

        string source;
        using (var stream = fileInfo.CreateReadStream())
        using (var reader = new StreamReader(stream))
            source = await reader.ReadToEndAsync(ct);

        if (!_parser.TryParse(source, out var template, out var error))
            throw new InvalidOperationException($"Failed to parse post template '{fileName}': {error}");

        var model = new
        {
            title = post.Title,
            author = post.Author,
            content_html = post.ContentHtml,
            multimedia = post.Multimedia.Select(m => new
            {
                url = m.FileUrl,
                title = m.Name,
                type = m.MediaType.ToString()
            }).ToList()
        };

        var context = new TemplateContext(model, _templateOptions);
        var writer = new StringWriter();
        await template.RenderAsync(writer, HtmlEncoder.Default, context);
        return writer.ToString();
    }
}
```

```liquid
{# src/MSG.BlazorApp.Infrastructure/Templates/Posts/default.liquid #}
<article class="post-default">
  <h1>{{ post.title }}</h1>
  <div class="author-badge">By {{ post.author }}</div>
  <div class="media-gallery">
    {% for item in post.multimedia %}
      {% if item.type == 'Image' %}
        <img src="{{ item.url }}" alt="{{ item.title }}" />
      {% endif %}
    {% endfor %}
  </div>
  <div class="content">{{ post.content_html }}</div>
</article>
```

- [ ] **Step 4: Verify the templates folder is copied to output**

The existing entry in `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`:

```xml
  <ItemGroup>
    <Content Include="Templates\**\*.liquid">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </Content>
  </ItemGroup>
```

already covers `Templates/Posts/*.liquid` since `**` is recursive — **no csproj change is needed**, just confirm this entry still exists as-is.

- [ ] **Step 5: Run the tests to verify they pass**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostTemplateRendererTests
```

Expected: PASS, all 4 tests.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateSettings.cs src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateRenderer.cs src/MSG.BlazorApp.Infrastructure/Templates/Posts/default.liquid tests/MSG.BlazorApp.Tests/Features/Posts/PostTemplateRendererTests.cs
git commit -m "feat: add Fluid-based Post template renderer"
```

---

## Task 10: Wire pre-render-on-save into PostService

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs`

**Interfaces:**
- Consumes: `IPostTemplateRenderer` (Task 9's interface from Task 4).
- Produces: `PostService` now writes `PreRenderedLiquidHtml` on every create/update that has `SelectedTemplateId` set.

- [ ] **Step 1: Add the failing tests**

Add this `using` to `tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs` (it's not yet imported):

```csharp
using MSG.BlazorApp.Application.Features.Posts;
```

Append to the `PostServiceTests` class. First add the renderer mock field:

```csharp
    private readonly Mock<IPostTemplateRenderer> _renderer;
```

Replace the constructor body's `_sut = new PostService(...)` line with:

```csharp
        _renderer = new Mock<IPostTemplateRenderer>();
        _renderer.Setup(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<PostDetailDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string templateId, PostDetailDto post, CancellationToken _) => $"<rendered:{templateId}>{post.Title}</rendered>");

        _sut = new PostService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, _renderer.Object, NullLogger<PostService>.Instance);
```

Then add these test methods to the class:

```csharp
    [Fact]
    public async Task CreateAsync_WithTemplateSelected_PersistsPreRenderedHtml()
    {
        var request = new CreatePostRequest
        {
            Title = "Templated Post",
            SeoUrl = "templated-post",
            Author = "Ana",
            Language = "es",
            SelectedTemplateId = "default"
        };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.PreRenderedLiquidHtml.Should().Be("<rendered:default>Templated Post</rendered>");
        _renderer.Verify(r => r.RenderAsync("default", It.IsAny<PostDetailDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithoutTemplate_LeavesPreRenderedHtmlNull()
    {
        var request = new CreatePostRequest
        {
            Title = "Plain Post",
            SeoUrl = "plain-post",
            Author = "Ana",
            Language = "es"
        };

        var result = await _sut.CreateAsync(request);

        result.Data!.PreRenderedLiquidHtml.Should().BeNull();
        _renderer.Verify(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<PostDetailDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_ClearingTemplate_NullsPreRenderedHtml()
    {
        var post = MakePost("Was Templated", "was-templated");
        post.SelectedTemplateId = "default";
        post.PreRenderedLiquidHtml = "<rendered:default>Was Templated</rendered>";
        await SeedPostAsync(post);

        var result = await _sut.UpdateAsync(new UpdatePostRequest
        {
            Id = post.Id,
            Title = "Was Templated",
            SeoUrl = "was-templated",
            Author = "Ana",
            Language = "es",
            SelectedTemplateId = null
        });

        result.Success.Should().BeTrue();
        var updated = await _db.Posts.AsNoTracking().FirstAsync(x => x.Id == post.Id);
        updated.PreRenderedLiquidHtml.Should().BeNull();
    }
```

- [ ] **Step 2: Run the tests to verify they fail**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostServiceTests
```

Expected: FAIL — `PostService` constructor doesn't accept `IPostTemplateRenderer` yet, and `CreateAsync`/`UpdateAsync` don't touch `PreRenderedLiquidHtml`.

- [ ] **Step 3: Wire the renderer into `PostService`**

In `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs`, add the `using MSG.BlazorApp.Application.Features.Posts;` line, then add the field and update the constructor:

```csharp
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly IPostTemplateRenderer _templateRenderer;
    private readonly ILogger<PostService> _logger;

    public PostService(
        IDbContextFactory<AppDbContext> dbFactory,
        ICurrentUserService currentUser,
        IPostTemplateRenderer templateRenderer,
        ILogger<PostService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _templateRenderer = templateRenderer;
        _logger = logger;
    }
```

In `CreateAsync`, replace the block from `db.Posts.Add(post);` through the `return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(created));` line with:

```csharp
            db.Posts.Add(post);
            await db.SaveChangesAsync(ct);

            if (!string.IsNullOrEmpty(post.SelectedTemplateId))
            {
                var draftDto = MapToDetailDto(post);
                post.PreRenderedLiquidHtml = await _templateRenderer.RenderAsync(post.SelectedTemplateId, draftDto, ct);
                await db.SaveChangesAsync(ct);
            }

            var created = await db.Posts.AsNoTracking()
                .Include(x => x.Multimedia)
                .FirstAsync(x => x.Id == post.Id, ct);

            return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(created));
```

In `UpdateAsync`, replace the line `await db.SaveChangesAsync(ct);` (the one right before `return ServiceResult.Ok();`) with:

```csharp
            if (!string.IsNullOrEmpty(post.SelectedTemplateId))
            {
                var draftDto = MapToDetailDto(post);
                post.PreRenderedLiquidHtml = await _templateRenderer.RenderAsync(post.SelectedTemplateId, draftDto, ct);
            }
            else
            {
                post.PreRenderedLiquidHtml = null;
            }

            await db.SaveChangesAsync(ct);
```

- [ ] **Step 4: Run the tests to verify they pass**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostServiceTests
```

Expected: PASS, all 14 tests.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/Posts/PostService.cs tests/MSG.BlazorApp.Tests/Features/Posts/PostServiceTests.cs
git commit -m "feat: pre-render Liquid template on Post save"
```

---

## Task 11: Feature registration (`AddPostsFeature`) and the `Features:PostsEnabled` flag

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Features/Posts/InfrastructurePostsFeatureExtensions.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Web/appsettings.json`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/InfrastructurePostsFeatureExtensionsTests.cs`

**Interfaces:**
- Consumes: `PostService`, `PostMultimediaService`, `PostTemplateRenderer`, `PostTemplateSettings`, `DocumentTextExtractor` (Tasks 6–9).
- Produces: one composition entry point, `AddPostsFeature(configuration)` — mirrors `AddLinkedInFeature` exactly, including being gated by a single flag check in `InfrastructureServiceExtensions`. This is the one piece a derived project needs to touch to disable or remove Posts later (see `.claude/memory/feature_module_removal_guide.md`).

- [ ] **Step 1: Write the failing test**

```csharp
// tests/MSG.BlazorApp.Tests/Features/Posts/InfrastructurePostsFeatureExtensionsTests.cs
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Infrastructure.Features.Posts;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class InfrastructurePostsFeatureExtensionsTests
{
    [Fact]
    public void AddPostsFeature_RegistersAllPostsServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        services.AddPostsFeature(configuration);
        var provider = services.BuildServiceProvider();

        provider.GetService<IPostService>().Should().BeNull(); // PostService needs AppDbContext/ICurrentUserService, not registered here
        services.Should().Contain(d => d.ServiceType == typeof(IPostService));
        services.Should().Contain(d => d.ServiceType == typeof(IPostMultimediaService));
        services.Should().Contain(d => d.ServiceType == typeof(IPostTemplateRenderer));
        services.Should().Contain(d => d.ServiceType == typeof(IDocumentTextExtractor));
    }
}
```

Note: the test asserts against the `ServiceCollection`'s registrations (`services.Should().Contain(...)`) rather than resolving `IPostService` from a built `ServiceProvider`, because `PostService` also needs `IDbContextFactory<AppDbContext>` and `ICurrentUserService` — dependencies this isolated unit test deliberately doesn't wire up. This matches the existing `InfrastructureLinkedInFeatureExtensionsTests` convention in this codebase.

- [ ] **Step 2: Run the test to verify it fails**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~InfrastructurePostsFeatureExtensionsTests
```

Expected: FAIL — `AddPostsFeature` does not exist yet.

- [ ] **Step 3: Write `InfrastructurePostsFeatureExtensions`**

```csharp
// src/MSG.BlazorApp.Infrastructure/Features/Posts/InfrastructurePostsFeatureExtensions.cs
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public static class InfrastructurePostsFeatureExtensions
{
    public static IServiceCollection AddPostsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PostTemplateSettings>(configuration.GetSection("Posts"));

        services.AddScoped<IPostService, PostService>();
        services.AddScoped<IPostMultimediaService, PostMultimediaService>();
        services.AddSingleton<IPostTemplateRenderer, PostTemplateRenderer>();
        services.AddScoped<IDocumentTextExtractor, DocumentTextExtractor>();

        return services;
    }
}
```

(`IPostTemplateRenderer` is singleton, matching `IEmailTemplateService`'s lifetime — it holds no per-request state, only a `FluidParser`/`TemplateOptions`/`IFileProvider` that are safe to share.)

- [ ] **Step 4: Gate the call from `InfrastructureServiceExtensions`**

Add this `using` to `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, alongside the other `using MSG.BlazorApp.Infrastructure.Features.*;` line (e.g. next to `using MSG.BlazorApp.Infrastructure.Features.LinkedIn;`):

```csharp
using MSG.BlazorApp.Infrastructure.Features.Posts;
```

Add this block near the existing LinkedIn flag check (`if (configuration.GetValue<bool>("Features:LinkedInEnabled")) { services.AddLinkedInFeature(configuration); }`):

```csharp
        if (configuration.GetValue<bool>("Features:PostsEnabled"))
        {
            services.AddPostsFeature(configuration);
        }
```

- [ ] **Step 5: Add the config section to `appsettings.json`**

Modify `src/MSG.BlazorApp.Web/appsettings.json` — add `PostsEnabled` next to `LinkedInEnabled` under `Features`, and a new top-level `Posts` section:

```json
"Features": {
  "LinkedInEnabled": true,
  "PostsEnabled": true
},
"Posts": {
  "TemplatesPath": "Templates/Posts"
}
```

(Merge these into the existing `Features` object and add `Posts` as a sibling of `LinkedIn` at the root — do not duplicate the `Features` key if one already exists.)

- [ ] **Step 6: Run the test to verify it passes**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~InfrastructurePostsFeatureExtensionsTests
```

Expected: PASS.

- [ ] **Step 7: Build and run the full test suite to verify nothing regressed**

```bash
dotnet build MSG.BlazorApp.slnx
dotnet test MSG.BlazorApp.slnx
```

Expected: `Build succeeded.` and all tests pass (existing + everything added in Tasks 5–11).

- [ ] **Step 8: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/Posts/InfrastructurePostsFeatureExtensions.cs src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs src/MSG.BlazorApp.Web/appsettings.json tests/MSG.BlazorApp.Tests/Features/Posts/InfrastructurePostsFeatureExtensionsTests.cs
git commit -m "feat: register Posts feature behind Features:PostsEnabled flag"
```

---

## Task 12: PostsController (Api)

**Files:**
- Create: `src/MSG.BlazorApp.Api/Controllers/Features/Posts/PostsController.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/PostsControllerTests.cs`

**Interfaces:**
- Consumes: `IPostService` (Task 4/6), `IConfiguration` (existing).
- Produces: `PostsController` — the mobile/admin-facing HTTP surface, JWT-authenticated per the approved design, namespace `MSG.BlazorApp.Api.Controllers.Features.Posts` (this is the one layer LinkedIn never needed a controller for, so this task extends the established per-layer isolation convention one level further, applying the same principle).

**Feature-flag behavior (per user decision):** the constructor takes `IConfiguration`. Every action checks `Features:PostsEnabled` first and returns `NotFound()` immediately if it's `false` — this avoids the alternative failure mode where `IPostService` isn't registered (feature disabled) and the controller throws a raw DI-resolution 500 instead. `[ApiController]`/`[Route]`/`[HttpGet]` attributes still exist at compile time regardless of the flag (ASP.NET Core discovers controllers via assembly scanning) — this per-action check is what actually makes the route behave as "not there" when disabled.

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Features/Posts/PostsControllerTests.cs
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;
using MSG.BlazorApp.Api.Controllers.Features.Posts;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostsControllerTests
{
    private readonly Mock<IPostService> _serviceMock = new();

    private static IConfiguration ConfigWithFlag(bool enabled) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Features:PostsEnabled"] = enabled.ToString() })
            .Build();

    private PostsController CreateSut(bool enabled = true) =>
        new(_serviceMock.Object, ConfigWithFlag(enabled));

    [Fact]
    public async Task GetPaged_ReturnsOk_WhenSuccessful()
    {
        var paged = new PagedResult<PostListItemDto> { Items = [], TotalCount = 0, Page = 0, PageSize = 25 };
        _serviceMock.Setup(s => s.GetPagedAsync(It.IsAny<PagedPostRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PagedResult<PostListItemDto>>.Ok(paged));

        var result = await CreateSut().GetPaged(new PagedPostRequest(), CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(paged);
    }

    [Fact]
    public async Task GetPaged_ReturnsNotFound_WhenFeatureDisabled()
    {
        var result = await CreateSut(enabled: false).GetPaged(new PagedPostRequest(), CancellationToken.None);

        result.Should().BeOfType<NotFoundResult>();
        _serviceMock.Verify(s => s.GetPagedAsync(It.IsAny<PagedPostRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetBySeoUrl_ReturnsOk_WhenFound()
    {
        var dto = new PostDetailDto { Id = Guid.NewGuid(), Title = "Post", SeoUrl = "post" };
        _serviceMock.Setup(s => s.GetBySeoUrlAsync("post", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PostDetailDto>.Ok(dto));

        var result = await CreateSut().GetBySeoUrl("post", CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be(dto);
    }

    [Fact]
    public async Task GetBySeoUrl_ReturnsNotFound_WhenMissing()
    {
        _serviceMock.Setup(s => s.GetBySeoUrlAsync("missing", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PostDetailDto>.Fail("Post not found."));

        var result = await CreateSut().GetBySeoUrl("missing", CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Create_ReturnsCreatedAtAction_WhenSuccessful()
    {
        var id = Guid.NewGuid();
        var dto = new PostDetailDto { Id = id, Title = "Post", SeoUrl = "post" };
        _serviceMock.Setup(s => s.CreateAsync(It.IsAny<CreatePostRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<PostDetailDto>.Ok(dto));

        var result = await CreateSut().Create(new CreatePostRequest { Title = "Post", SeoUrl = "post" }, CancellationToken.None);

        var created = result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.ActionName.Should().Be(nameof(PostsController.GetById));
        created.RouteValues!["id"].Should().Be(id);
    }

    [Fact]
    public async Task Update_ReturnsBadRequest_WhenRouteAndBodyIdMismatch()
    {
        var id = Guid.NewGuid();
        var result = await CreateSut().Update(id, new UpdatePostRequest { Id = Guid.NewGuid() }, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
        _serviceMock.Verify(s => s.UpdateAsync(It.IsAny<UpdatePostRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_ReturnsNoContent_WhenSuccessful()
    {
        var id = Guid.NewGuid();
        _serviceMock.Setup(s => s.UpdateAsync(It.IsAny<UpdatePostRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok());

        var result = await CreateSut().Update(id, new UpdatePostRequest { Id = id }, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_ReturnsNoContent_WhenSuccessful()
    {
        var id = Guid.NewGuid();
        _serviceMock.Setup(s => s.DeleteAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok());

        var result = await CreateSut().Delete(id, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_ReturnsNotFound_WhenMissing()
    {
        var id = Guid.NewGuid();
        _serviceMock.Setup(s => s.DeleteAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("Post not found."));

        var result = await CreateSut().Delete(id, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostsControllerTests
```

Expected: FAIL — `PostsController` does not exist yet.

- [ ] **Step 3: Write `PostsController`**

```csharp
// src/MSG.BlazorApp.Api/Controllers/Features/Posts/PostsController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Api.Controllers.Features.Posts;

[ApiController]
[Route("api/posts")]
public class PostsController : ControllerBase
{
    private readonly IPostService _postService;
    private readonly IConfiguration _configuration;

    public PostsController(IPostService postService, IConfiguration configuration)
    {
        _postService = postService;
        _configuration = configuration;
    }

    private bool FeatureDisabled => !_configuration.GetValue<bool>("Features:PostsEnabled");

    [HttpGet]
    [Authorize(Policy = "Permission:Posts.View")]
    public async Task<IActionResult> GetPaged([FromQuery] PagedPostRequest request, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.GetPagedAsync(request, ct);
        return result.Success ? Ok(result.Data) : BadRequest(new { message = result.Message });
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "Permission:Posts.View")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.GetByIdAsync(id, ct);
        return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    [HttpGet("by-slug/{seoUrl}")]
    [Authorize(Policy = "Permission:Posts.View")]
    public async Task<IActionResult> GetBySeoUrl(string seoUrl, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.GetBySeoUrlAsync(seoUrl, ct);
        return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    [HttpPost]
    [Authorize(Policy = "Permission:Posts.Add")]
    public async Task<IActionResult> Create([FromBody] CreatePostRequest request, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.CreateAsync(request, ct);
        if (!result.Success || result.Data is null)
            return MapFailure(result.Message);

        return CreatedAtAction(nameof(GetById), new { id = result.Data.Id }, result.Data);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "Permission:Posts.Edit")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePostRequest request, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        if (id != request.Id)
            return BadRequest(new { message = "Route id and request Id must match." });

        var result = await _postService.UpdateAsync(request, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "Permission:Posts.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.DeleteAsync(id, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    private IActionResult MapFailure(string? message) => message switch
    {
        "Access denied." => Forbid(),
        "Post not found." => NotFound(new { message }),
        _ => BadRequest(new { message })
    };
}
```

Note: `GetBySeoUrl` uses route `by-slug/{seoUrl}` rather than `{seoUrl}` directly on the controller's `api/posts` base, to avoid ambiguity with `{id:guid}` (a `Guid`-typed route constraint already disambiguates `GetById`, but an explicit segment keeps the two reads unambiguous for any slug value, including ones that could parse as a GUID).

- [ ] **Step 4: Run the tests to verify they pass**

```bash
dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PostsControllerTests
```

Expected: PASS, all 9 tests.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Api/Controllers/Features/Posts/PostsController.cs tests/MSG.BlazorApp.Tests/Features/Posts/PostsControllerTests.cs
git commit -m "feat: add Posts API controller with feature-flag guard"
```

---

## Task 13: Rich text editor package + PostList admin page

**Files:**
- Modify: `src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj`
- Modify: `src/MSG.BlazorApp.Web/_Imports.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostList.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostList.razor.cs`

**Interfaces:**
- Consumes: `IPostService.GetPagedAsync`/`DeleteAsync` (Task 6), `PostListItemDto` (Task 2).
- Produces: `/content/posts` admin list page — the entry point Task 14/15's editor navigates from/to.

No unit test for this task — it's a Razor page with no extractable logic beyond what `PostServiceTests` (Task 6) already covers; verification is a successful build plus the manual smoke check called out in Task 18.

**Feature-flag fallback:** per the Global Constraints' compile-time route caveat, this page injects `IServiceProvider` and resolves `IPostService` via `ServiceProvider.GetService<IPostService>()` rather than `[Inject] IPostService` directly — exact pattern as `Composer.razor.cs` in the LinkedIn feature. If the flag is off, `IPostService` was never registered, `GetService<T>()` returns `null`, and the page shows a "feature disabled" `MudAlert` instead of crashing.

- [ ] **Step 1: Add the `MudExRichTextEditor` package reference**

Add to `src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj`, inside the existing `<ItemGroup>` with `MudBlazor`:

```xml
    <PackageReference Include="MudExRichTextEditor" Version="*" />
```

```bash
dotnet restore MSG.BlazorApp.slnx
```

Pin the resolved version explicitly in the csproj afterward (replace `*` with whatever version `dotnet restore` picked), matching how every other `PackageReference` in this codebase pins an exact version.

- [ ] **Step 2: Add the `@using` to `_Imports.razor`**

Add to `src/MSG.BlazorApp.Web/_Imports.razor`:

```razor
@using MudExRichTextEditor
```

- [ ] **Step 3: Write `PostList.razor.cs`**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostList.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Web.Services;
using MudBlazor;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PostList
{
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private IPostService? _postService;
    private bool _featureDisabled;
    private MudTable<PostListItemDto> _table = default!;
    private string _searchString = string.Empty;

    protected override void OnInitialized()
    {
        _postService = ServiceProvider.GetService<IPostService>();
        _featureDisabled = _postService is null;
    }

    private async Task<TableData<PostListItemDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedPostRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "CreatedAt",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString
            };

            var result = await _postService!.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<PostListItemDto> { Items = [], TotalItems = 0 };

            return new TableData<PostListItemDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<PostListItemDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task DeletePost(PostListItemDto post)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Posts.DeleteConfirmTitle"],
            string.Format(L["Posts.DeleteConfirmMessage"], post.Title),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await _postService!.DeleteAsync(post.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.PostDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
```

- [ ] **Step 4: Write `PostList.razor`**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostList.razor *@
@page "/content/posts"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Policy = "Permission:Posts.View")]
@using MSG.BlazorApp.Contracts.Posts

<AppPageTitle Title="@L["Posts.ListTitle"]" />

@if (_featureDisabled)
{
    <MudAlert Severity="Severity.Info" Class="mt-4">@L["Posts.FeatureDisabled"]</MudAlert>
}
else
{
    <div class="d-flex flex-column">
        <div class="d-flex justify-space-between align-center mb-4">
            <MudText Typo="Typo.h4">@L["Posts.ListTitle"]</MudText>
            <AuthorizeView Policy="Permission:Posts.Add" Context="addCtx">
                <MudButton Variant="Variant.Filled" Color="Color.Primary"
                           StartIcon="@Icons.Material.Filled.Add"
                           OnClick="@(() => Navigation.NavigateTo("/content/posts/new"))">
                    @L["Posts.CreateButton"]
                </MudButton>
            </AuthorizeView>
        </div>

        <MudPaper Elevation="2" Class="pa-4">
            <MudTextField @bind-Value="_searchString" Label="@L["Common.Search"]"
                          Adornment="Adornment.Start" AdornmentIcon="@Icons.Material.Filled.Search"
                          Immediate="true" DebounceInterval="300"
                          ValueChanged="@(async (string _) => await _table.ReloadServerData())"
                          Class="mb-4" />

            <MudTable @ref="_table" T="PostListItemDto" ServerData="ServerReload" Hover="true" Breakpoint="Breakpoint.Sm">
                <HeaderContent>
                    <MudTh><MudTableSortLabel SortLabel="Title" T="PostListItemDto">@L["Posts.ColumnTitle"]</MudTableSortLabel></MudTh>
                    <MudTh>@L["Posts.ColumnAuthor"]</MudTh>
                    <MudTh>@L["Posts.ColumnStatus"]</MudTh>
                    <MudTh>@L["Posts.ColumnActive"]</MudTh>
                    <MudTh><MudTableSortLabel SortLabel="CreatedAt" T="PostListItemDto">@L["Posts.ColumnCreatedAt"]</MudTableSortLabel></MudTh>
                    <MudTh>@L["Common.Actions"]</MudTh>
                </HeaderContent>
                <RowTemplate>
                    <MudTd DataLabel="@L["Posts.ColumnTitle"]">@context.Title</MudTd>
                    <MudTd DataLabel="@L["Posts.ColumnAuthor"]">@context.Author</MudTd>
                    <MudTd DataLabel="@L["Posts.ColumnStatus"]">@context.Status</MudTd>
                    <MudTd DataLabel="@L["Posts.ColumnActive"]">
                        <MudChip T="string" Color="@(context.IsCurrentlyActive ? Color.Success : Color.Default)" Size="Size.Small">
                            @(context.IsCurrentlyActive ? L["Common.Yes"] : L["Common.No"])
                        </MudChip>
                    </MudTd>
                    <MudTd DataLabel="@L["Posts.ColumnCreatedAt"]">@context.CreatedAt.ToLocalTime().ToString("g")</MudTd>
                    <MudTd DataLabel="@L["Common.Actions"]">
                        <MudIconButton Icon="@Icons.Material.Filled.Edit"
                                       OnClick="@(() => Navigation.NavigateTo($"/content/posts/{context.Id}/edit"))" />
                        <AuthorizeView Policy="Permission:Posts.Delete" Context="delCtx">
                            <MudIconButton Icon="@Icons.Material.Filled.Delete" Color="Color.Error"
                                           OnClick="@(() => DeletePost(context))" />
                        </AuthorizeView>
                    </MudTd>
                </RowTemplate>
                <PagerContent>
                    <MudTablePager />
                </PagerContent>
            </MudTable>
        </MudPaper>
    </div>
}
```

- [ ] **Step 5: Build to verify**

```bash
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.` (resx keys referenced here don't exist yet — added in Task 17 — but `IStringLocalizer` never fails to compile or run on a missing key, it just falls back to the key text, so the build and runtime both work before Task 17 lands).

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj src/MSG.BlazorApp.Web/_Imports.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostList.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostList.razor.cs
git commit -m "feat: add MudExRichTextEditor dependency and Post admin list page"
```

---

## Task 14: PostEditor — Core Content, Template preview, Scheduling tabs

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor.cs`

**Interfaces:**
- Consumes: `IPostService` (Task 6), `IPostMultimediaService` (Task 7), `IPostTemplateRenderer.GetAvailableTemplateIds`/`RenderAsync` (Task 9), `IDocumentTextExtractor` (Task 8), `UpdatePostRequest` (Task 2), `DatePickerHelper.Format` (existing), `<MudExRichTextEdit>` (Task 13).
- Produces: `PostEditor` page skeleton and its first 3 tabs — Task 15 adds the remaining 2 tabs and the save/submit wiring onto this same partial class and markup file.

This task builds the page shell and the first three tabs' markup/state; the actual `HandleCreate`/`HandleSave` submission logic (which needs the multimedia list from Tab 4) is added in Task 15. `OnInitializedAsync` here is complete and independently useful (loads an existing post for edit) even before Task 15 lands.

**Feature-flag fallback:** same pattern as `PostList` (Task 13) — inject `IServiceProvider`, resolve all four Posts services via `GetService<T>()`, and show a "feature disabled" panel if any come back null (they're all registered together by `AddPostsFeature`, so in practice either all four resolve or none do).

- [ ] **Step 1: Write `PostEditor.razor.cs`**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor.cs
using Blazored.FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Web.Components.Shared;
using MSG.BlazorApp.Web.Services;
using MudBlazor;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PostEditor
{
    [Parameter] public Guid? Id { get; set; }

    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private IPostService? _postService;
    private IPostMultimediaService? _multimediaService;
    private IPostTemplateRenderer? _templateRenderer;
    private IDocumentTextExtractor? _documentTextExtractor;
    private bool _featureDisabled;

    private FluentValidationValidator _fluentValidator = default!;

    private readonly UpdatePostRequest _model = new();
    private List<MediaUploadItem> _mediaItems = [];
    private IReadOnlyList<string> _templateIds = [];
    private string? _templatePreviewHtml;
    private bool _previewLoading;
    private string _title = string.Empty;
    private bool _initializing = true;
    private bool _saving;
    private DateRange _validRange = new(null, null);

    protected override async Task OnInitializedAsync()
    {
        _postService = ServiceProvider.GetService<IPostService>();
        _multimediaService = ServiceProvider.GetService<IPostMultimediaService>();
        _templateRenderer = ServiceProvider.GetService<IPostTemplateRenderer>();
        _documentTextExtractor = ServiceProvider.GetService<IDocumentTextExtractor>();

        if (_postService is null || _multimediaService is null || _templateRenderer is null || _documentTextExtractor is null)
        {
            _featureDisabled = true;
            _initializing = false;
            return;
        }

        _templateIds = _templateRenderer.GetAvailableTemplateIds();

        if (Id.HasValue)
        {
            _title = L["Posts.EditTitle"];
            var result = await _postService.GetByIdAsync(Id.Value);
            if (!result.Success || result.Data is null)
            {
                Notification.ShowError(L["Posts.LoadError"]);
                Navigation.NavigateTo("/content/posts");
                return;
            }

            var post = result.Data;
            _model.Id = post.Id;
            _model.Title = post.Title;
            _model.SeoUrl = post.SeoUrl;
            _model.ShortDescription = post.ShortDescription;
            _model.ContentHtml = post.ContentHtml;
            _model.Status = post.Status;
            _model.ValidFrom = post.ValidFrom;
            _model.ValidTo = post.ValidTo;
            _model.Author = post.Author;
            _model.Language = post.Language;
            _model.SelectedTemplateId = post.SelectedTemplateId;
            _model.MetaTitle = post.Seo.MetaTitle;
            _model.MetaDescription = post.Seo.MetaDescription;
            _model.MetaKeywords = post.Seo.MetaKeywords;
            _model.CanonicalUrl = post.Seo.CanonicalUrl;
            _model.OgImageUrl = post.Seo.OgImageUrl;
            _validRange = new DateRange(post.ValidFrom, post.ValidTo);

            _mediaItems = post.Multimedia.Select(m => new MediaUploadItem
            {
                ExistingId = m.Id,
                ExistingFileUrl = m.FileUrl,
                Name = m.Name,
                Description = m.Description,
                MediaType = m.MediaType,
                DisplayOrder = m.DisplayOrder,
                IsPrimary = m.IsPrimary
            }).ToList();
        }
        else
        {
            _title = L["Posts.CreateTitle"];
        }

        _initializing = false;
    }

    private void OnValidRangeChanged(DateRange? range)
    {
        _validRange = range ?? new DateRange(null, null);
        _model.ValidFrom = _validRange.Start;
        _model.ValidTo = _validRange.End;
    }

    private void OnTitleChanged(string title)
    {
        _model.Title = title;
        if (Id is null)
            _model.SeoUrl = SlugFromTitle(title);
    }

    private static string SlugFromTitle(string title)
    {
        var lowered = title.Trim().ToLowerInvariant();
        var slug = System.Text.RegularExpressions.Regex.Replace(lowered, @"[^a-z0-9\s-]", "");
        slug = System.Text.RegularExpressions.Regex.Replace(slug, @"[\s-]+", "-").Trim('-');
        return slug;
    }

    private async Task RefreshTemplatePreview()
    {
        if (string.IsNullOrEmpty(_model.SelectedTemplateId))
        {
            _templatePreviewHtml = null;
            return;
        }

        _previewLoading = true;
        try
        {
            var previewDto = new PostDetailDto
            {
                Title = _model.Title,
                Author = _model.Author,
                ContentHtml = _model.ContentHtml,
                Multimedia = _mediaItems
                    .Where(m => !m.IsMarkedForDeletion)
                    .Select(m => new PostMultimediaDto
                    {
                        Name = m.Name,
                        FileUrl = m.ExistingFileUrl ?? m.PreviewSrc ?? string.Empty,
                        MediaType = m.MediaType
                    }).ToList()
            };
            _templatePreviewHtml = await _templateRenderer!.RenderAsync(_model.SelectedTemplateId, previewDto);
        }
        catch (FileNotFoundException)
        {
            _templatePreviewHtml = null;
        }
        finally
        {
            _previewLoading = false;
        }
    }
}
```

- [ ] **Step 2: Write `PostEditor.razor` — page shell + Tabs 1–3**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor *@
@page "/content/posts/new"
@page "/content/posts/{Id:guid}/edit"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Policy = "Permission:Posts.View")]
@using MSG.BlazorApp.Contracts.Posts
@using MSG.BlazorApp.Domain.Entities.Posts
@using MSG.BlazorApp.Web.Components.Shared
@using MSG.BlazorApp.Web.Helpers

<AppPageTitle Title="@_title" />

@if (_featureDisabled)
{
    <MudAlert Severity="Severity.Info" Class="mt-4">@L["Posts.FeatureDisabled"]</MudAlert>
}
else
{
    <div class="d-flex flex-column">
        <div class="d-flex align-center mb-4 gap-2">
            <MudIconButton Icon="@Icons.Material.Filled.ArrowBack"
                           OnClick="@(() => Navigation.NavigateTo("/content/posts"))" />
            <MudText Typo="Typo.h4">@_title</MudText>
        </div>

        @if (_initializing)
        {
            <MudProgressCircular Indeterminate="true" />
        }
        else
        {
            <EditForm Model="_model" OnSubmit="HandleSave">
                <FluentValidationValidator @ref="_fluentValidator" />
                <MudTabs Elevation="2" Rounded="true" ApplyEffectsToContainer="true">
                    <MudTabPanel Text="@L["Posts.TabCoreContent"]">
                        <MudGrid Class="pa-4">
                            <MudItem xs="12">
                                <MudTextField Value="_model.Title" ValueChanged="OnTitleChanged"
                                              Label="@L["Posts.FieldTitle"]" Variant="Variant.Outlined"
                                              For="@(() => _model.Title)" />
                            </MudItem>
                            <MudItem xs="12" sm="6">
                                <MudTextField @bind-Value="_model.SeoUrl" Label="@L["Posts.FieldSeoUrl"]"
                                              Variant="Variant.Outlined" For="@(() => _model.SeoUrl)" />
                            </MudItem>
                            <MudItem xs="12" sm="6">
                                <MudTextField @bind-Value="_model.Language" Label="@L["Posts.FieldLanguage"]"
                                              Variant="Variant.Outlined" For="@(() => _model.Language)" />
                            </MudItem>
                            <MudItem xs="12" sm="6">
                                <MudTextField @bind-Value="_model.Author" Label="@L["Posts.FieldAuthor"]"
                                              Variant="Variant.Outlined" For="@(() => _model.Author)" />
                            </MudItem>
                            <MudItem xs="12">
                                <MudTextField @bind-Value="_model.ShortDescription" Label="@L["Posts.FieldShortDescription"]"
                                              Variant="Variant.Outlined" Lines="3" For="@(() => _model.ShortDescription)" />
                            </MudItem>
                            <MudItem xs="12">
                                <MudText Typo="Typo.subtitle2" Class="mb-1">@L["Posts.FieldContent"]</MudText>
                                <MudExRichTextEdit @bind-Value="_model.ContentHtml" Height="400" />
                            </MudItem>
                        </MudGrid>
                    </MudTabPanel>

                    <MudTabPanel Text="@L["Posts.TabTemplateLayout"]">
                        <MudGrid Class="pa-4">
                            <MudItem xs="12" sm="6">
                                <MudSelect T="string" Value="_model.SelectedTemplateId"
                                           ValueChanged="@(async (string? v) => { _model.SelectedTemplateId = v; await RefreshTemplatePreview(); })"
                                           Label="@L["Posts.FieldTemplate"]" Variant="Variant.Outlined"
                                           Clearable="true">
                                    @foreach (var templateId in _templateIds)
                                    {
                                        <MudSelectItem Value="@templateId">@templateId</MudSelectItem>
                                    }
                                </MudSelect>
                                <MudButton Class="mt-2" Variant="Variant.Outlined"
                                           OnClick="RefreshTemplatePreview" Disabled="_previewLoading">
                                    @L["Posts.RefreshPreview"]
                                </MudButton>
                            </MudItem>
                            <MudItem xs="12">
                                @if (_previewLoading)
                                {
                                    <MudProgressCircular Indeterminate="true" />
                                }
                                else if (!string.IsNullOrEmpty(_templatePreviewHtml))
                                {
                                    <MudPaper Outlined="true" Class="pa-4">
                                        @((MarkupString)_templatePreviewHtml)
                                    </MudPaper>
                                }
                            </MudItem>
                        </MudGrid>
                    </MudTabPanel>

                    <MudTabPanel Text="@L["Posts.TabScheduling"]">
                        <MudGrid Class="pa-4">
                            <MudItem xs="12" sm="6">
                                <MudDateRangePicker DateRange="_validRange" DateRangeChanged="OnValidRangeChanged"
                                                     Label="@L["Posts.FieldValidRange"]" Variant="Variant.Outlined"
                                                     DateFormat="@DatePickerHelper.Format" />
                            </MudItem>
                            <MudItem xs="12" sm="6">
                                <MudSelect T="PostStatus" @bind-Value="_model.Status"
                                           Label="@L["Posts.FieldStatus"]" Variant="Variant.Outlined">
                                    @foreach (var status in Enum.GetValues<PostStatus>())
                                    {
                                        <MudSelectItem Value="status">@status</MudSelectItem>
                                    }
                                </MudSelect>
                            </MudItem>
                        </MudGrid>
                    </MudTabPanel>
                </MudTabs>
            </EditForm>
        }
    </div>
}
```

- [ ] **Step 3: Build to verify**

```bash
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.` (the form's submit button and Tabs 4–5 are added in Task 15 — the page compiles and renders without them, it just has no save action yet).

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor.cs
git commit -m "feat: add PostEditor page shell with Core Content, Template, and Scheduling tabs"
```

---

## Task 15: PostEditor — Multimedia, SEO tabs, Import Document, save wiring

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor.cs`

**Interfaces:**
- Consumes: `IPostMultimediaService` (Task 7), `IDocumentTextExtractor` (Task 8), `MultimediaUpload.razor` (existing), `MediaUploadItem` (existing).
- Produces: a fully working create/edit save path — the last piece needed before `PostList` (Task 13) links to a functional editor.

- [ ] **Step 1: Add save/import logic to `PostEditor.razor.cs`**

Add these fields near the top of the class (with the other private fields):

```csharp
    private IBrowserFile? _pendingDocument;
```

Add `using Microsoft.AspNetCore.Components.Forms;` to the top of the file.

Add these methods to the class. All calls to the four Posts services use the null-forgiving operator (`_postService!`, `_multimediaService!`, `_documentTextExtractor!`) because these methods are only ever reachable when `_featureDisabled` is `false` — the `else` branch in the markup (Step 2) never renders the form, and therefore never wires up `OnClick`/`OnSubmit`, when the feature is disabled:

```csharp
    private async Task HandleSave()
    {
        if (!await _fluentValidator.ValidateAsync())
            return;

        _saving = true;
        try
        {
            if (Id.HasValue)
                await HandleUpdate();
            else
                await HandleCreate();
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task HandleCreate()
    {
        var uploadedMedia = new List<(MediaUploadItem item, string fileUrl)>();
        foreach (var media in _mediaItems.Where(m => m.PendingFileStream is not null))
        {
            var uploadResult = await _multimediaService!.SaveFileAsync(media.PendingFileStream!, media.PendingFile!.Name);
            if (!uploadResult.Success)
            {
                Notification.ShowError(uploadResult.Message ?? L["Errors.GenericError"]);
                return;
            }
            uploadedMedia.Add((media, uploadResult.Data!));
        }

        var createRequest = new CreatePostRequest
        {
            Title = _model.Title,
            SeoUrl = _model.SeoUrl,
            ShortDescription = _model.ShortDescription,
            ContentHtml = _model.ContentHtml,
            Status = _model.Status,
            ValidFrom = _model.ValidFrom,
            ValidTo = _model.ValidTo,
            Author = _model.Author,
            Language = _model.Language,
            SelectedTemplateId = _model.SelectedTemplateId,
            MetaTitle = _model.MetaTitle,
            MetaDescription = _model.MetaDescription,
            MetaKeywords = _model.MetaKeywords,
            CanonicalUrl = _model.CanonicalUrl,
            OgImageUrl = _model.OgImageUrl
        };

        var postResult = await _postService!.CreateAsync(createRequest);
        if (!postResult.Success || postResult.Data is null)
        {
            Notification.ShowError(postResult.Message ?? L["Errors.GenericError"]);
            return;
        }

        var postId = postResult.Data.Id;
        foreach (var (media, fileUrl) in uploadedMedia)
        {
            await _multimediaService!.AddAsync(new AddPostMultimediaRequest
            {
                PostId = postId,
                Name = media.Name,
                Description = media.Description,
                FileUrl = fileUrl,
                MediaType = media.MediaType,
                DisplayOrder = media.DisplayOrder,
                IsPrimary = media.IsPrimary
            });
        }

        Notification.ShowSuccess(L["Msg.PostCreated"]);
        Navigation.NavigateTo("/content/posts");
    }

    private async Task HandleUpdate()
    {
        foreach (var media in _mediaItems.Where(m => m.IsMarkedForDeletion && m.ExistingId.HasValue))
        {
            await _multimediaService!.DeleteAsync(media.ExistingId!.Value);
        }

        foreach (var media in _mediaItems.Where(m => !m.IsMarkedForDeletion && m.PendingFileStream is not null))
        {
            var uploadResult = await _multimediaService!.SaveFileAsync(media.PendingFileStream!, media.PendingFile!.Name);
            if (!uploadResult.Success)
            {
                Notification.ShowError(uploadResult.Message ?? L["Errors.GenericError"]);
                return;
            }

            await _multimediaService!.AddAsync(new AddPostMultimediaRequest
            {
                PostId = Id!.Value,
                Name = media.Name,
                Description = media.Description,
                FileUrl = uploadResult.Data!,
                MediaType = media.MediaType,
                DisplayOrder = media.DisplayOrder,
                IsPrimary = media.IsPrimary
            });
        }

        foreach (var media in _mediaItems.Where(m => !m.IsMarkedForDeletion && m.ExistingId.HasValue))
        {
            await _multimediaService!.UpdateAsync(new UpdatePostMultimediaRequest
            {
                Id = media.ExistingId!.Value,
                Name = media.Name,
                Description = media.Description,
                MediaType = media.MediaType,
                DisplayOrder = media.DisplayOrder,
                IsPrimary = media.IsPrimary
            });
        }

        var postResult = await _postService!.UpdateAsync(_model);
        if (postResult.Success)
        {
            Notification.ShowSuccess(L["Msg.PostUpdated"]);
            Navigation.NavigateTo("/content/posts");
        }
        else
        {
            Notification.ShowError(postResult.Message ?? L["Errors.GenericError"]);
        }
    }

    private void OnDocumentSelected(IBrowserFile file) => _pendingDocument = file;

    private async Task ImportDocument()
    {
        if (_pendingDocument is null) return;

        try
        {
            await using var stream = _pendingDocument.OpenReadStream(maxAllowedSize: 20 * 1024 * 1024);
            var text = await _documentTextExtractor!.ExtractPlainTextAsync(stream, _pendingDocument.Name);

            var paragraphs = text.Split(
                [Environment.NewLine + Environment.NewLine], StringSplitOptions.RemoveEmptyEntries);
            var html = string.Join(string.Empty, paragraphs.Select(p => $"<p>{System.Net.WebUtility.HtmlEncode(p)}</p>"));

            _model.ContentHtml += html;
            Notification.ShowSuccess(L["Posts.ImportSuccess"]);
        }
        catch (NotSupportedException)
        {
            Notification.ShowError(L["Posts.ImportUnsupportedFormat"]);
        }
        finally
        {
            _pendingDocument = null;
        }
    }
```

- [ ] **Step 2: Add Tabs 4–5 and the action bar to `PostEditor.razor`**

Insert this new tab panel immediately after the `Posts.TabScheduling` `MudTabPanel` closes (before the closing `</MudTabs>` tag):

```razor
                    <MudTabPanel Text="@L["Posts.TabMultimedia"]">
                        <MudPaper Elevation="0" Class="pa-4">
                            <MultimediaUpload EnableReorder="true"
                                              Mode="UploadMode.DropZone"
                                              Multiple="true"
                                              Accept=".jpg,.jpeg,.png,.webp,.gif,.mp4,.webm,.mp3,.wav"
                                              @bind-MediaItems="_mediaItems" />
                        </MudPaper>
                    </MudTabPanel>

                    <MudTabPanel Text="@L["Posts.TabSeo"]">
                        <MudGrid Class="pa-4">
                            <MudItem xs="12">
                                <MudTextField @bind-Value="_model.MetaTitle" Label="@L["Posts.FieldMetaTitle"]" Variant="Variant.Outlined" />
                            </MudItem>
                            <MudItem xs="12">
                                <MudTextField @bind-Value="_model.MetaDescription" Label="@L["Posts.FieldMetaDescription"]" Variant="Variant.Outlined" Lines="2" />
                            </MudItem>
                            <MudItem xs="12">
                                <MudTextField @bind-Value="_model.MetaKeywords" Label="@L["Posts.FieldMetaKeywords"]" Variant="Variant.Outlined" />
                            </MudItem>
                            <MudItem xs="12" sm="6">
                                <MudTextField @bind-Value="_model.CanonicalUrl" Label="@L["Posts.FieldCanonicalUrl"]" Variant="Variant.Outlined" />
                            </MudItem>
                            <MudItem xs="12" sm="6">
                                <MudTextField @bind-Value="_model.OgImageUrl" Label="@L["Posts.FieldOgImageUrl"]" Variant="Variant.Outlined" />
                            </MudItem>
                        </MudGrid>
                    </MudTabPanel>
```

Replace the closing `</MudTabs>` + `</EditForm>` at the end of the form with the action bar in between:

```razor
                </MudTabs>

                <MudPaper Elevation="0" Class="pa-4 d-flex align-center justify-space-between gap-2">
                    <div class="d-flex align-center gap-2">
                        <InputFile OnChange="@(e => OnDocumentSelected(e.File))" style="display:none" id="post-doc-import" accept=".docx,.pdf" />
                        <MudButton HtmlTag="label" for="post-doc-import" Variant="Variant.Outlined" StartIcon="@Icons.Material.Filled.UploadFile">
                            @L["Posts.ImportDocumentButton"]
                        </MudButton>
                        @if (_pendingDocument is not null)
                        {
                            <MudText Typo="Typo.body2">@_pendingDocument.Name</MudText>
                            <MudButton Variant="Variant.Filled" Color="Color.Secondary" OnClick="ImportDocument">
                                @L["Posts.ImportApplyButton"]
                            </MudButton>
                        }
                    </div>
                    <div class="d-flex gap-2">
                        <MudButton Variant="Variant.Outlined" OnClick="@(() => Navigation.NavigateTo("/content/posts"))">
                            @L["Common.Cancel"]
                        </MudButton>
                        <AuthorizeView Policy="@(Id.HasValue ? "Permission:Posts.Edit" : "Permission:Posts.Add")" Context="saveCtx">
                            <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled" Color="Color.Primary" Disabled="_saving">
                                @(_saving ? L["Common.Saving"] : L["Common.Save"])
                            </MudButton>
                        </AuthorizeView>
                    </div>
                </MudPaper>
            </EditForm>
        }
    </div>
}
```

- [ ] **Step 3: Build to verify**

```bash
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.`

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostEditor.razor.cs
git commit -m "feat: add Multimedia/SEO tabs, document import, and save wiring to PostEditor"
```

---

## Task 16: PostViewer + SeoHead shared components

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/SeoHead.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/SeoHead.razor.cs`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor.cs`

**Interfaces:**
- Consumes: `PostListItemDto`, `PostDetailDto`, `SeoMetadataDto` (Task 2), `<MudExRichTextEdit ReadOnly>` (Task 13).
- Produces: `ArticleViewMode` enum + `PostViewer` component — the reusable display surface any future public-facing post page would consume. These live under `Components/Pages/Features/Posts/` rather than the generic `Components/Shared/` bucket, since they're Posts-specific — `Components/Shared/` is reserved for components genuinely reused across features (like `MultimediaUpload`, which Items also uses).

- [ ] **Step 1: Write `SeoHead.razor.cs` and `SeoHead.razor`**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/SeoHead.razor.cs
using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class SeoHead
{
    [Parameter, EditorRequired] public SeoMetadataDto Seo { get; set; } = default!;
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;
}
```

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/SeoHead.razor *@
<PageTitle>@(string.IsNullOrEmpty(Seo.MetaTitle) ? Title : Seo.MetaTitle)</PageTitle>
<HeadContent>
    @if (!string.IsNullOrEmpty(Seo.MetaDescription))
    {
        <meta name="description" content="@Seo.MetaDescription" />
    }
    @if (!string.IsNullOrEmpty(Seo.MetaKeywords))
    {
        <meta name="keywords" content="@Seo.MetaKeywords" />
    }
    @if (!string.IsNullOrEmpty(Seo.CanonicalUrl))
    {
        <link rel="canonical" href="@Seo.CanonicalUrl" />
    }
    <meta property="og:title" content="@(string.IsNullOrEmpty(Seo.MetaTitle) ? Title : Seo.MetaTitle)" />
    @if (!string.IsNullOrEmpty(Seo.MetaDescription))
    {
        <meta property="og:description" content="@Seo.MetaDescription" />
    }
    @if (!string.IsNullOrEmpty(Seo.OgImageUrl))
    {
        <meta property="og:image" content="@Seo.OgImageUrl" />
    }
</HeadContent>
```

- [ ] **Step 2: Write `PostViewer.razor.cs`**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor.cs
using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public enum ArticleViewMode { Card, ListItem, Detail }

public partial class PostViewer
{
    [Parameter] public ArticleViewMode Mode { get; set; } = ArticleViewMode.Card;
    [Parameter] public PostListItemDto? ListItem { get; set; }
    [Parameter] public PostDetailDto? Detail { get; set; }

    private static string MediaIcon(MediaType type) => type switch
    {
        MediaType.Video => Icons.Material.Filled.VideoFile,
        MediaType.Audio => Icons.Material.Filled.AudioFile,
        _ => Icons.Material.Filled.Image
    };
}
```

- [ ] **Step 3: Write `PostViewer.razor`**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor *@
@using MSG.BlazorApp.Domain.Enums

@switch (Mode)
{
    case ArticleViewMode.Card when ListItem is not null:
        <MudCard>
            @if (!string.IsNullOrEmpty(ListItem.FeaturedImage))
            {
                <MudCardMedia Image="@ListItem.FeaturedImage" Height="160" />
            }
            <MudCardContent>
                <MudText Typo="Typo.h6">@ListItem.Title</MudText>
                <MudText Typo="Typo.body2" Class="mud-text-truncate" Style="display:-webkit-box;-webkit-line-clamp:3;-webkit-box-orient:vertical;overflow:hidden;">
                    @ListItem.ShortDescription
                </MudText>
                <div class="d-flex align-center gap-2 mt-2">
                    <MudText Typo="Typo.caption">@ListItem.Author</MudText>
                    <MudChip T="string" Size="Size.Small">@ListItem.Language</MudChip>
                    <MudChip T="string" Size="Size.Small" Color="@(ListItem.IsCurrentlyActive ? Color.Success : Color.Default)">
                        @(ListItem.IsCurrentlyActive ? "Active" : "Inactive")
                    </MudChip>
                </div>
            </MudCardContent>
        </MudCard>
        break;

    case ArticleViewMode.ListItem when ListItem is not null:
        <div class="d-flex align-center justify-space-between pa-2">
            <div>
                <MudText Typo="Typo.subtitle1">@ListItem.Title</MudText>
                <MudText Typo="Typo.caption">@ListItem.Author &middot; @ListItem.SeoUrl</MudText>
            </div>
            <MudText Typo="Typo.caption">
                @(ListItem.ValidFrom?.ToString("d") ?? "-") &ndash; @(ListItem.ValidTo?.ToString("d") ?? "-")
            </MudText>
        </div>
        break;

    case ArticleViewMode.Detail when Detail is not null:
        <SeoHead Seo="Detail.Seo" Title="Detail.Title" />
        <article>
            <MudText Typo="Typo.h3">@Detail.Title</MudText>
            <MudText Typo="Typo.subtitle1" Class="mb-4">By @Detail.Author</MudText>

            @if (!string.IsNullOrEmpty(Detail.PreRenderedLiquidHtml))
            {
                @((MarkupString)Detail.PreRenderedLiquidHtml)
            }
            else
            {
                <MudExRichTextEdit Value="@Detail.ContentHtml" ReadOnly="true" />
            }

            @if (Detail.Multimedia.Any(m => m.MediaType is MediaType.Video or MediaType.Audio))
            {
                <div class="d-flex flex-column gap-2 mt-4">
                    @foreach (var media in Detail.Multimedia.Where(m => m.MediaType is MediaType.Video or MediaType.Audio))
                    {
                        @if (media.MediaType == MediaType.Video)
                        {
                            <video controls src="@media.FileUrl" style="max-width:100%"></video>
                        }
                        else
                        {
                            <audio controls src="@media.FileUrl"></audio>
                        }
                    }
                </div>
            }
        </article>
        break;
}
```

- [ ] **Step 4: Build to verify**

```bash
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.`

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/SeoHead.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/SeoHead.razor.cs src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor.cs
git commit -m "feat: add PostViewer and SeoHead components"
```

---

## Task 17: Navigation entry + resx keys

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Consumes: `Features:PostsEnabled` config key (Task 11).
- Produces: all `Posts.*`, `PostMultimedia.*`, `Nav.Content`, `Nav.Posts`, `Msg.Post*`, and the three `Validation.*` keys referenced by Tasks 5 and 13–16, plus the nav gate.

- [ ] **Step 1: Add the `PostsEnabled` property**

`NavMenu.razor.cs` already injects `IConfiguration Configuration` and exposes `LinkedInEnabled` the same way — add a sibling property:

```csharp
    private bool LinkedInEnabled => Configuration.GetValue<bool>("Features:LinkedInEnabled");
    private bool PostsEnabled => Configuration.GetValue<bool>("Features:PostsEnabled");
```

- [ ] **Step 2: Add the nav entry**

In `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`, add this new block right after the `Catalog` group's closing `</AuthorizeView>` (after line 17):

```razor
    @if (PostsEnabled)
    {
        <AuthorizeView Policy="Permission:Posts.View">
            <MudNavGroup Title="@L["Nav.Content"]" Icon="@Icons.Material.Filled.Article" Expanded="false">
                <MudNavLink Href="/content/posts" Icon="@Icons.Material.Filled.PostAdd" Match="NavLinkMatch.Prefix">
                    @L["Nav.Posts"]
                </MudNavLink>
            </MudNavGroup>
        </AuthorizeView>
    }
```

- [ ] **Step 3: Add the resx keys (Spanish, default culture)**

Add these `<data>` entries to `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, following the file's existing `<data name="..." xml:space="preserve"><value>...</value></data>` format:

| Key | Value (es) |
|---|---|
| `Nav.Content` | Contenido |
| `Nav.Posts` | Publicaciones |
| `Posts.FeatureDisabled` | Esta función está deshabilitada. |
| `Posts.ListTitle` | Publicaciones |
| `Posts.CreateTitle` | Nueva publicación |
| `Posts.EditTitle` | Editar publicación |
| `Posts.CreateButton` | Nueva publicación |
| `Posts.ColumnTitle` | Título |
| `Posts.ColumnAuthor` | Autor |
| `Posts.ColumnStatus` | Estado |
| `Posts.ColumnActive` | Activa |
| `Posts.ColumnCreatedAt` | Creada |
| `Posts.DeleteConfirmTitle` | Eliminar publicación |
| `Posts.DeleteConfirmMessage` | ¿Eliminar la publicación "{0}"? |
| `Posts.LoadError` | No se pudo cargar la publicación. |
| `Posts.TabCoreContent` | Contenido |
| `Posts.TabTemplateLayout` | Plantilla |
| `Posts.TabScheduling` | Programación |
| `Posts.TabMultimedia` | Multimedia |
| `Posts.TabSeo` | SEO |
| `Posts.FieldTitle` | Título |
| `Posts.FieldSeoUrl` | URL (slug) |
| `Posts.FieldLanguage` | Idioma |
| `Posts.FieldAuthor` | Autor |
| `Posts.FieldShortDescription` | Descripción breve |
| `Posts.FieldContent` | Contenido |
| `Posts.FieldTemplate` | Plantilla |
| `Posts.FieldValidRange` | Vigencia |
| `Posts.FieldStatus` | Estado |
| `Posts.FieldMetaTitle` | Meta título |
| `Posts.FieldMetaDescription` | Meta descripción |
| `Posts.FieldMetaKeywords` | Palabras clave |
| `Posts.FieldCanonicalUrl` | URL canónica |
| `Posts.FieldOgImageUrl` | Imagen Open Graph |
| `Posts.RefreshPreview` | Actualizar vista previa |
| `Posts.ImportDocumentButton` | Importar documento (.docx/.pdf) |
| `Posts.ImportApplyButton` | Insertar en contenido |
| `Posts.ImportSuccess` | Documento importado correctamente. |
| `Posts.ImportUnsupportedFormat` | Formato no compatible. Use .docx o .pdf. |
| `PostMultimedia.FieldName` | Nombre |
| `PostMultimedia.FieldDescription` | Descripción |
| `PostMultimedia.FieldFileUrl` | Archivo |
| `Msg.PostCreated` | Publicación creada correctamente. |
| `Msg.PostUpdated` | Publicación actualizada correctamente. |
| `Msg.PostDeleted` | Publicación eliminada correctamente. |
| `Validation.SeoUrlInvalidFormat` | La URL solo puede contener minúsculas, números y guiones. |
| `Validation.PostSeoUrlAlreadyExists` | Ya existe una publicación con esa URL. |
| `Validation.ValidToBeforeValidFrom` | La fecha de fin no puede ser anterior a la fecha de inicio. |

Example of the exact XML shape to add (repeat for each row above):

```xml
  <data name="Posts.ListTitle" xml:space="preserve">
    <value>Publicaciones</value>
  </data>
```

- [ ] **Step 4: Add the same keys (English) to `SharedResource.en-US.resx`**

| Key | Value (en-US) |
|---|---|
| `Nav.Content` | Content |
| `Nav.Posts` | Posts |
| `Posts.FeatureDisabled` | This feature is disabled. |
| `Posts.ListTitle` | Posts |
| `Posts.CreateTitle` | New Post |
| `Posts.EditTitle` | Edit Post |
| `Posts.CreateButton` | New Post |
| `Posts.ColumnTitle` | Title |
| `Posts.ColumnAuthor` | Author |
| `Posts.ColumnStatus` | Status |
| `Posts.ColumnActive` | Active |
| `Posts.ColumnCreatedAt` | Created |
| `Posts.DeleteConfirmTitle` | Delete Post |
| `Posts.DeleteConfirmMessage` | Delete the post "{0}"? |
| `Posts.LoadError` | Failed to load the post. |
| `Posts.TabCoreContent` | Content |
| `Posts.TabTemplateLayout` | Template |
| `Posts.TabScheduling` | Scheduling |
| `Posts.TabMultimedia` | Multimedia |
| `Posts.TabSeo` | SEO |
| `Posts.FieldTitle` | Title |
| `Posts.FieldSeoUrl` | URL (slug) |
| `Posts.FieldLanguage` | Language |
| `Posts.FieldAuthor` | Author |
| `Posts.FieldShortDescription` | Short description |
| `Posts.FieldContent` | Content |
| `Posts.FieldTemplate` | Template |
| `Posts.FieldValidRange` | Validity |
| `Posts.FieldStatus` | Status |
| `Posts.FieldMetaTitle` | Meta title |
| `Posts.FieldMetaDescription` | Meta description |
| `Posts.FieldMetaKeywords` | Keywords |
| `Posts.FieldCanonicalUrl` | Canonical URL |
| `Posts.FieldOgImageUrl` | Open Graph image |
| `Posts.RefreshPreview` | Refresh preview |
| `Posts.ImportDocumentButton` | Import Document (.docx/.pdf) |
| `Posts.ImportApplyButton` | Insert into content |
| `Posts.ImportSuccess` | Document imported successfully. |
| `Posts.ImportUnsupportedFormat` | Unsupported format. Use .docx or .pdf. |
| `PostMultimedia.FieldName` | Name |
| `PostMultimedia.FieldDescription` | Description |
| `PostMultimedia.FieldFileUrl` | File |
| `Msg.PostCreated` | Post created successfully. |
| `Msg.PostUpdated` | Post updated successfully. |
| `Msg.PostDeleted` | Post deleted successfully. |
| `Validation.SeoUrlInvalidFormat` | The URL may only contain lowercase letters, numbers, and hyphens. |
| `Validation.PostSeoUrlAlreadyExists` | A post with that URL already exists. |
| `Validation.ValidToBeforeValidFrom` | The end date cannot be before the start date. |

- [ ] **Step 5: Build and run the full test suite**

```bash
dotnet build MSG.BlazorApp.slnx
dotnet test MSG.BlazorApp.slnx
```

Expected: `Build succeeded.` and all tests pass, including `AppFeaturesTests` (verify it doesn't hardcode the feature/group count in a way that breaks when `Posts`/`Content` are added — if it does, update that test's expected count).

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor.cs src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add Posts navigation entry (flag-gated) and localization keys"
```

---

## Task 18: Final verification

**Files:** none (verification only).

- [ ] **Step 1: Full build**

```bash
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded.` with zero warnings about the new `Post`/`PostMultimedia` query-filter mismatch (confirms the `HasQueryFilter(m => !m.Post.IsDeleted)` from Task 3 is correctly wired).

- [ ] **Step 2: Full test run**

```bash
dotnet test MSG.BlazorApp.slnx
```

Expected: all tests pass — existing suite plus every test added in Tasks 5, 6, 7, 8, 9, 10, 11, 12, and 17's `AppFeaturesTests` check.

- [ ] **Step 3: Manual smoke test — feature enabled**

```bash
dotnet run --project src/MSG.BlazorApp.Web
```

With `Features:PostsEnabled: true` (the default set in Task 11), log in as `admin@msgapp.com` / `Admin@123456`, confirm:
- "Content" → "Posts" appears in the nav.
- Create a post with the `default` template selected, some multimedia, and SEO fields; confirm it saves and the list shows it.
- Edit the post, clear the template, save, and confirm `PreRenderedLiquidHtml` is cleared (check via the "Template & Layout" tab preview going blank).
- Use "Import Document" with a small `.docx` and a `.pdf` file, confirm text lands in the content editor.

- [ ] **Step 4: Manual smoke test — feature disabled (removability check)**

Stop the app, set `Features:PostsEnabled` to `false` in `appsettings.json` (or `appsettings.Development.json`/user secrets, whichever this project actually reads at runtime), restart, and confirm:
- "Content" → "Posts" no longer appears in the nav.
- Navigating directly to `/content/posts` shows the "feature disabled" alert instead of crashing.
- A direct `GET /api/posts` call (e.g. via the Scalar UI at whatever path this project's Api project exposes it) returns `404`, not a `500`.

Restore `Features:PostsEnabled` to `true` afterward so the feature stays on by default for this project.

- [ ] **Step 5: Report results**

Summarize build output and test pass/fail counts per the project rule in `CLAUDE.md` ("Report build and test results before considering the task done").

- [ ] **Step 6: Final commit (if any smoke-test fixes were needed)**

```bash
git add -A
git commit -m "fix: address issues found during Posts Manager smoke test"
```

(Skip this step entirely if the smoke test found nothing to fix.)
