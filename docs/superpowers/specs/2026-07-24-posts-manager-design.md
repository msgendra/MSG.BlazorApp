# Posts Manager — Design Spec

Date: 2026-07-24

## Objective

Build a flexible, high-performance Posts (articles/notes) management and rendering
system in C# / Blazor, following this codebase's existing Clean Architecture
conventions (see `CLAUDE.md`, `.claude/memory/*`). The system supports SEO fields,
validity ranges, multimedia assets (image/video/audio), Word/PDF text import,
Liquid-based custom layout rendering, and rich text editing.

**Core performance principle: Write-Heavy, Read-Light.** Expensive work (Liquid
rendering) happens once, on save. Every read — admin list, mobile feed, mobile
detail — is as cheap as the use case allows, enforced structurally through
separate list/detail DTOs and EF projections, not just by convention.

## Naming

The feature is user-facing "Posts Manager"; the domain model uses `Post` (not
`Article`) throughout, matching the user's final decision: entity `Post`, enum
`PostStatus`, child entity `PostMultimedia`, service `IPostTemplateRenderer`,
table `Posts` / `PostMultimedia`, admin routes under `/content/posts/...`,
resx key namespace `Posts.*`, API routes `/api/posts`.

## Feature Module Structure

Posts Manager is built as an optional, removable feature module — the same
isolation convention already established by the LinkedIn integration (see
`.claude/memory/feature_module_removal_guide.md` and
`.claude/memory/project_linkedin_integration.md`), so a derived project that
doesn't need Posts can flag-disable or fully delete it later without hunting
for scattered references.

**Per-layer folder convention** (mirrors LinkedIn exactly):

| Layer | Folder |
|---|---|
| Domain | `Entities/Posts/` (entities, enum, and value object together — matches how `LinkedInConnectionType`/`LinkedInPostStatus` sit beside their entities) |
| Contracts | `Posts/` at the top level (matches `Contracts/LinkedIn/`) |
| Application | `Features/Posts/` — service interfaces **and** validators live here, not in the shared `Interfaces/`/`Validators/` folders. LinkedIn's own retrospective flags validators-in-a-shared-folder as the one mistake that made its removal harder — Posts avoids repeating it. |
| Infrastructure | `Features/Posts/` — service implementations, the Fluid template renderer, the document extractor, and `PostTemplateSettings` all live here, not in `Services/`/`Settings/` |
| Web | `Components/Pages/Features/Posts/` — admin pages, plus `PostViewer`/`SeoHead` (Posts-specific, so they move out of the generic `Components/Shared/` bucket LinkedIn never needed to use for this) |
| Api | `Controllers/Features/Posts/` — extends the same convention one layer LinkedIn never needed (LinkedIn has no Api-project controller) |
| Tests | `Features/Posts/` under the test project root |

**Feature flag:** `Features:PostsEnabled` in `appsettings.json`, read in exactly the same two composition spots LinkedIn uses:
- `InfrastructureServiceExtensions.AddInfrastructureServices` — `if (configuration.GetValue<bool>("Features:PostsEnabled")) { services.AddPostsFeature(configuration); }`, where `AddPostsFeature` is the one new extension method (mirrors `AddLinkedInFeature`) that registers every Posts service.
- `NavMenu.razor.cs` — a `PostsEnabled` bool property gates the nav entry, exactly like `LinkedInEnabled`.

**Compile-time route caveat (same as LinkedIn):** Blazor `@page` routes and MVC controller routes are both discovered at compile time / via assembly scanning, regardless of whether the flag is on. Disabling the flag only stops DI registration — it doesn't remove the route. Two consequences, handled the same way LinkedIn's `Composer.razor.cs` handles it:
- **Blazor pages** (`PostList`, `PostEditor`): inject `IServiceProvider` instead of the service directly, resolve via `ServiceProvider.GetService<IPostService>()` in `OnInitializedAsync`, and show a "feature disabled" `MudAlert` instead of the normal UI when it comes back null.
- **`PostsController`** (Api project, new territory LinkedIn didn't need): the constructor takes `IConfiguration`, and every action returns `NotFound()` immediately if `Features:PostsEnabled` is `false` — otherwise a disabled feature would surface as a raw DI-resolution 500 instead of a clean 404.

## Domain Model

```csharp
// MSG.BlazorApp.Domain/Entities/Posts/PostStatus.cs
public enum PostStatus { Draft, Published, Archived, Scheduled }

// MSG.BlazorApp.Domain/Entities/Posts/SeoMetadata.cs — EF owned type
public class SeoMetadata
{
    public string MetaTitle { get; set; } = string.Empty;
    public string MetaDescription { get; set; } = string.Empty;
    public string MetaKeywords { get; set; } = string.Empty;
    public string CanonicalUrl { get; set; } = string.Empty;
    public string OgImageUrl { get; set; } = string.Empty;
}

// MSG.BlazorApp.Domain/Entities/Posts/Post.cs
public class Post : SoftDeletableEntity
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;

    // Slug — unique, auto-generated from Title but editable.
    // NOT the same as Seo.CanonicalUrl: SeoUrl is the internal routing slug
    // (used by GET /api/posts/{seoUrl}); CanonicalUrl is the full absolute
    // SEO-authoritative URL, defaulted from SeoUrl but independently overridable
    // (e.g. syndicated content pointing canonical back to the original source).
    public string SeoUrl { get; set; } = string.Empty;

    public string ShortDescription { get; set; } = string.Empty;
    public string ContentHtml { get; set; } = string.Empty;

    public PostStatus Status { get; set; } = PostStatus.Draft;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    // IsCurrentlyActive is NOT persisted — computed in the service/DTO layer only.
    // No background job ever mutates Status based on dates (manual-status decision).

    public string Author { get; set; } = string.Empty;
    public string Language { get; set; } = "es";   // plain ISO code string, NOT an FK
                                                     // to the Language admin lookup entity

    public SeoMetadata Seo { get; set; } = new();
    public string? SelectedTemplateId { get; set; }        // .liquid filename/id, nullable
    public string? PreRenderedLiquidHtml { get; set; }      // cached render output

    public List<PostMultimedia> Multimedia { get; set; } = new();
}

// MSG.BlazorApp.Domain/Entities/Posts/PostMultimedia.cs — same shape as ItemMultimedia
public class PostMultimedia : AuditableEntity
{
    public int Id { get; set; }
    public Guid PostId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string FileUrl { get; set; } = string.Empty;
    public MediaType MediaType { get; set; }   // existing enum: Image, Video, Document, Audio
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }        // drives FeaturedImage / default OgImageUrl
    public Post Post { get; set; } = null!;
}
```

Design decisions filling gaps in the original request:
- `SeoUrl` was referenced ("fetch by SeoUrl", "Tab 1: SeoUrl auto-generated from
  Title") but missing from the supplied `Article` class — added explicitly, with
  a unique index and async uniqueness validation (same `MustAsync` pattern as
  `Item.Name`/`ItemCategory.Name`).
- `Post.Id` is `Guid` (per the original request), a deliberate deviation from
  this codebase's usual `int` PK convention on other admin entities.
- `SeoMetadata` is an EF **owned type** (`OwnsOne`) — columns live directly on
  `Posts` (e.g. `Seo_MetaTitle`), avoiding a join on every detail read.
- `Language` is a free-text ISO code, not an FK to the `Language` lookup entity
  (that entity governs UI localization, an unrelated concern).

## EF Configuration

```csharp
builder.Entity<Post>(e =>
{
    e.ToTable("Posts");
    e.Property(p => p.Title).HasMaxLength(300).IsRequired();
    e.Property(p => p.SeoUrl).HasMaxLength(300).IsRequired();
    e.HasIndex(p => p.SeoUrl).IsUnique();
    e.Property(p => p.Status).HasConversion<string>();
    e.OwnsOne(p => p.Seo);
});

builder.Entity<PostMultimedia>(e =>
{
    e.ToTable("PostMultimedia");
    e.Property(m => m.MediaType).HasConversion<string>();
    e.HasOne(m => m.Post).WithMany(p => p.Multimedia)
        .HasForeignKey(m => m.PostId).OnDelete(DeleteBehavior.Cascade);
    e.HasQueryFilter(m => !m.Post.IsDeleted);   // matches Post's soft-delete filter
});
```

One EF migration adds `Posts` + `PostMultimedia` + the `SeoUrl` unique index.

## Services

### `IPostTemplateRenderer` (`Application/Features/Posts/`, implemented in `Infrastructure/Features/Posts/`)

```csharp
public interface IPostTemplateRenderer
{
    Task<IReadOnlyList<string>> GetAvailableTemplateIdsAsync(CancellationToken ct);
    Task<string> RenderAsync(string templateId, PostDetailDto post, CancellationToken ct);
}
```

- Templates are files at `Infrastructure/Templates/Posts/{templateId}.liquid`,
  `CopyToOutputDirectory` — same mechanism as the email templates. Adding a new
  layout means adding a file; no admin UI or DB table for templates.
- Uses `TemplateOptions.MemberAccessStrategy.IgnoreCasing = true`, exposing
  `post.title`, `post.author`, `post.content_html`, `post.multimedia`
  (`{url, title, type}` per item) — same casing convention as email templates.
- Mirrors `FluidEmailTemplateService` exactly: parses the template fresh on every
  `RenderAsync` call rather than adding a manual cache layer. Safe because
  rendering only ever happens on save or on an explicit preview click in the
  editor — never on a hot read path — so the extra parse cost is immaterial,
  and it keeps this codebase's two Fluid-based renderers consistent with each
  other. `TemplateOptions` and `FluidParser` are still created once (singleton)
  and reused, per Fluid's own performance guidance.
- **Pre-render on save** (write-heavy): after `PostService.CreateAsync` /
  `UpdateAsync` persists the row, if `SelectedTemplateId` is set, call
  `RenderAsync` and store the result back into `PreRenderedLiquidHtml` in the
  same operation. If `SelectedTemplateId` is cleared, `PreRenderedLiquidHtml` is
  nulled so Detail view falls back to raw `ContentHtml`. Done inline
  (synchronous, not a Hangfire job) — Liquid rendering is microseconds—milliseconds
  and the caller is already waiting on the save round-trip.

### `IDocumentTextExtractor` (`Application/Features/Posts/`, implemented in `Infrastructure/Features/Posts/`)

```csharp
public interface IDocumentTextExtractor
{
    Task<string> ExtractPlainTextAsync(Stream fileStream, string fileName, CancellationToken ct);
}
```

- Dispatches on file extension.
- `.docx`: `WordprocessingDocument.Open(stream, isEditable: false)`, iterate
  `Body.Elements<Paragraph>()`, join each paragraph's `.InnerText` with blank
  lines between paragraphs. This discards all run/style formatting by design
  (strips embedded document styling, per the requirement).
- `.pdf`: `PdfDocument.Open(stream)`, iterate `document.GetPages()`, extract via
  `ContentOrderTextExtractor.GetText(page)` — **not** `page.Text`, which does not
  preserve reading order (confirmed against PdfPig's own docs).
- Returns plain text. The caller (editor UI) wraps blank-line-separated chunks
  into `<p>` tags and inserts them into `ContentHtml` (per the "always into
  ContentHtml" decision — no per-import destination picker).
- New package references: `DocumentFormat.OpenXml`, `PdfPig` — both added to
  `MSG.BlazorApp.Infrastructure.csproj`.

### `PostMultimediaService` (`Infrastructure/Features/Posts/`)

Mirrors `ItemMultimediaService` exactly:
- `SaveFileAsync` writes to `{WebRootPath}/uploads/Posts/{Guid:N}{ext}`, returns
  `/uploads/Posts/{filename}`.
- `SetPrimaryAsync` clears `IsPrimary` on siblings in one transaction before
  setting the target — drives `FeaturedImage` (list/card view) and the default
  `Seo.OgImageUrl`.
- Local disk today; storage boundary (`SaveFileAsync`) is the only piece that
  would change to move to Azure Blob/S3/Cloudinary later — DB only ever stores
  the resulting URL + MIME/media-type metadata, never raw bytes.
- UI reuses the existing shared `MultimediaUpload.razor` component
  (`EnableReorder="true"`, `@bind-MediaItems`) — no new upload component.

## Payload Splitting (DTOs)

```csharp
// List/Feed — admin PostList AND the mobile feed endpoint share this. Target <5KB.
public record PostListItemDto(
    Guid Id, string Title, string SeoUrl, string ShortDescription,
    string? FeaturedImage, string Author, string Language, PostStatus Status,
    DateTime? ValidFrom, DateTime? ValidTo, bool IsCurrentlyActive);

// Detail — full payload, fetched only when a single post is opened.
public record PostDetailDto(
    Guid Id, string Title, string SeoUrl, string ShortDescription,
    string ContentHtml, string? PreRenderedLiquidHtml, string? SelectedTemplateId,
    PostStatus Status, DateTime? ValidFrom, DateTime? ValidTo, bool IsCurrentlyActive,
    string Author, string Language, SeoMetadataDto Seo, List<PostMultimediaDto> Multimedia);
```

`IPostService.GetPagedAsync` projects directly to `PostListItemDto` in the EF
query — `ContentHtml`, `Seo`, and `Multimedia` are never selected, so Postgres
never reads those columns for list queries (not just "the app ignores them
after loading" — they're excluded from the SQL projection itself).
`GetBySeoUrlAsync` / `GetByIdAsync` return `PostDetailDto`.

`FeaturedImage` is derived at query time exactly like `Item.CoverImageUrl`:
primary multimedia item's `FileUrl`, ordered by `IsPrimary desc, DisplayOrder`,
never stored as a column.

## Web Layer

### `PostEditor.razor` (admin)

Unified create/edit page at `/content/posts/new` and
`/content/posts/{id:guid}/edit` (same unified-request pattern as `ItemForm`,
`Id = Guid.Empty` means create). 5 `MudTabs`:

1. **Core Content** — Title, SeoUrl (auto-slug from Title, editable, async
   uniqueness validated), Language, ShortDescription,
   `<MudExRichTextEdit @bind-Value="_model.ContentHtml">`.
2. **Template & Layout** — dropdown populated from
   `GetAvailableTemplateIdsAsync`, side-by-side live preview pane that calls
   `RenderAsync` on demand (debounced — not on every keystroke).
3. **Scheduling & Status** — `MudDateRangePicker` for `ValidFrom`/`ValidTo`
   (existing `DatePickerHelper` standard + null guard per
   `project_audit_log.md`), `PostStatus` selector. Validator: `ValidTo` must be
   ≥ `ValidFrom` when both are set.
4. **Multimedia Manager** — `<MultimediaUpload EnableReorder="true"
   @bind-MediaItems="_mediaItems">`, deferred-upload-until-submit, same as
   `ItemForm`.
5. **SEO Metadata** — MetaTitle / MetaDescription / MetaKeywords /
   CanonicalUrl (auto-filled from `{AppBaseUrl}/posts/{SeoUrl}` when empty,
   independently overridable) / OgImageUrl, with a small OG preview card.

Action bar: **"Import Document (.docx/.pdf)"** — file picker, calls
`IDocumentTextExtractor.ExtractPlainTextAsync`, wraps result into `<p>` blocks,
appends/inserts into `ContentHtml`.

### `PostViewer.razor` (`Web/Components/Pages/Features/Posts/`)

Single component, `ArticleViewMode` enum: `Card`, `ListItem`, `Detail`.

- `Card` / `ListItem` parameters are typed as `PostListItemDto` — not `PostDetailDto`
  with unused fields. This makes it structurally impossible to accidentally
  render `ContentHtml`/`Seo`/`Multimedia` in a feed context, because those
  properties don't exist on the type the component receives.
  - `Card`: FeaturedImage, Title, ShortDescription (truncated 3 lines), Author,
    Language tag, active-status badge.
  - `ListItem`: dense row — Title, Author, date range, SeoUrl slug.
- `Detail` takes `PostDetailDto`.
  - If `PreRenderedLiquidHtml` is non-null (the common case — every save with a
    template selected produces this): render via `MarkupString` directly. No
    editor component is instantiated on this path — cheapest possible read.
  - Only when `SelectedTemplateId` is null does it fall back to
    `<MudExRichTextEdit Value="@ContentHtml" ReadOnly="true">`.
  - Renders embedded video/audio players from `Multimedia` based on `MediaType`.
  - Injects `Seo` into `<PageTitle>` / Open Graph `<HeadContent>` meta tags via
    a small shared `SeoHead.razor` component.

### API (`MSG.BlazorApp.Api/Controllers/Features/Posts/PostsController.cs`)

JWT-authenticated, same convention as `ItemCategoriesController` (per decision:
consistent auth over an anonymous public feed). Every action additionally
short-circuits to `NotFound()` when `Features:PostsEnabled` is `false` — see
"Feature Module Structure" above.

```
GET    /api/posts?page=&pageSize=&status=&language=   -> PagedResult<PostListItemDto>
                                                           [Authorize(Policy="Permission:Posts.View")]
GET    /api/posts/{seoUrl}                             -> PostDetailDto
                                                           [Authorize(Policy="Permission:Posts.View")]
POST   /api/posts                                      -> [Authorize(Policy="Permission:Posts.Add")]
PUT    /api/posts/{id:guid}                            -> [Authorize(Policy="Permission:Posts.Edit")]
DELETE /api/posts/{id:guid}                            -> [Authorize(Policy="Permission:Posts.Delete")]
```

Mobile clients need `Posts.View` only — no Edit/Add/Delete — to read the feed
and detail endpoints; the same JWT auth pipeline as the rest of the API
(`AuthController`, `JwtTokenService`) applies, no new auth mechanism.

## Permissions & Navigation

- `AppFeatures.Groups["Content"] = [Posts]` — new group (separate from
  `Catalog`), features `Posts.View` / `Posts.Add` / `Posts.Edit` / `Posts.Delete`.
  Picked up automatically by `SeedDataService` via `AppFeatures.All`.
- New admin nav section "Content" → "Posts", additionally gated by
  `@if (PostsEnabled)` reading `Features:PostsEnabled` — see "Feature Module
  Structure" above.
- Resx key namespace: `Posts.*`.

## Rich Text Editor

Package: **`MudExRichTextEditor`** (`dotnet add package MudExRichTextEditor`,
component `<MudExRichTextEdit>`) — confirmed via Context7 docs as its own
NuGet package (distinct from `MudBlazor.Extensions`, which does not contain
this component). Built on Quill; supports `@bind-Value` (HTML string) and a
`ReadOnly` bool parameter, used both in the editor (Tab 1) and as the Detail
fallback render path.

## Out of Scope for This Iteration

- **No Redis/CDN cache** — `PreRenderedLiquidHtml` lives in the `Posts` table
  only. The file-storage path (`PostMultimediaService.SaveFileAsync`) is
  structured so only its internals need to change to move to Azure
  Blob/S3/Cloudinary later; no schema change required.
- **No automatic status transitions** — no Hangfire job flips
  `Scheduled → Published` / `Published → Archived` based on dates. Visibility
  is gated everywhere by the computed `IsCurrentlyActive`, not by `Status`
  alone. `Status` is purely an editorial/manual field.
- **No DB-managed template CRUD** — Liquid templates are files added by a
  developer; no `PostTemplate` entity or admin authoring UI.

## Testing Plan

- `PostServiceTests`: CRUD; `GetPagedAsync` projects to `PostListItemDto` only
  (assert no heavy columns loaded); `SeoUrl` uniqueness; pre-render-on-save
  calls `IPostTemplateRenderer` and persists `PreRenderedLiquidHtml`; clearing
  `SelectedTemplateId` nulls `PreRenderedLiquidHtml` back out.
- `PostMultimediaServiceTests`: save/delete file, `SetPrimaryAsync` clears
  siblings — mirrors `ItemMultimediaServiceTests`.
- `PostTemplateRendererTests`: renders a fixture `.liquid` template against a
  `PostDetailDto`; asserts template-not-found throws; asserts available-template
  discovery lists `.liquid` files by id.
- `DocumentTextExtractorTests`: fixture `.docx`/`.pdf` files; asserts extracted
  text strips styling; asserts the PDF path uses `ContentOrderTextExtractor`
  (reading-order correctness).
- Validators: `CreatePostRequestValidator` / `UpdatePostRequestValidator`
  (`TestValidateAsync`, async `SeoUrl` uniqueness per the `MustAsync`
  two-chain pattern in `dotnet-architecture.md`); `ValidTo >= ValidFrom` rule.
- `PostsControllerTests` (Api): permission-gated CRUD; `GetBySeoUrl` 404
  mapping; list endpoint response shape is `PostListItemDto` only.

Per project rule, after implementation: build (`dotnet build
MSG.BlazorApp.slnx`) and run tests (`dotnet test MSG.BlazorApp.slnx`), report
results before considering the feature done.
