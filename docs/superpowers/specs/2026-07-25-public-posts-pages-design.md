# Public Posts Pages — Design Spec

Date: 2026-07-25

## Objective

Expose the existing Posts Manager content to anonymous visitors via two new
public-facing pages: a paginated list and a detail page addressed by SEO slug.
Both must be fast, cacheable, crawlable (real HTTP status codes, proper SEO
meta tags), and isolated from the authenticated admin experience — no login,
no admin chrome, no editor affordances.

This is additive to the existing `feature/posts-manager` branch. It reuses the
Posts feature module's domain/contracts/service layer as-is; it does not
change the admin editor, the API controller, or the data model.

## Routes & Data Flow

| Route | Purpose | Backing call |
|---|---|---|
| `/posts` | Paginated list of active posts, newest first | `IPostService.GetPagedAsync` with a new `ActiveOnly` filter |
| `/posts/{seoUrl}` | Full post detail by slug | `IPostService.GetBySeoUrlAsync(seoUrl)` |

**Active-only filtering.** `PagedPostRequest` gains a `bool ActiveOnly` property
(default `false`, so the existing admin `PostList` is unaffected). When `true`,
`PostService.GetPagedAsync` adds `x.Status == PostStatus.Published &&
(x.ValidFrom == null || x.ValidFrom <= now) && (x.ValidTo == null || x.ValidTo
>= now)` to the query — the same condition already used to compute
`IsCurrentlyActive` on the projected DTO, just promoted to a `Where` clause so
inactive/scheduled/expired posts never leave the database for the public list.

**Detail page activity check.** `GetBySeoUrlAsync` stays generic (unchanged)
because the admin editor also calls it to open drafts for editing. The public
detail page itself checks `dto.IsCurrentlyActive` after the call and treats
`false` the same as "not found" (see Error Handling) — this keeps the
active-window rule in exactly one place (the DTO's computed property) rather
than duplicating it into a second service method.

**Components reused as-is:** `PostViewer` (`ArticleViewMode.ListItem` for the
list, `ArticleViewMode.Detail` for the detail page) and `SeoHead` — both
already exist in `Components/Pages/Features/Posts/` and are render-mode
agnostic, so no changes needed there.

## Rendering Mode

Static SSR (no `@rendermode` attribute) for both new pages. No interactivity
is required (no forms, no live updates) — Static SSR means no persistent
SignalR circuit per visitor, which is the correct choice for anonymous,
potentially high-traffic, cacheable content, and it's what makes
`HttpContext.Response.StatusCode` writes and Output Caching work cleanly, since
those depend on a single request/response cycle rather than a long-lived
circuit.

## Layout

New `Components/Layout/PublicLayout.razor` — mirrors `AuthLayout`'s simplicity
(no sidebar, no permission checks, no user menu) but sized for content rather
than a centered form: a slim `MudAppBar` (brand name, link back to `/posts`)
plus `MudMainContent` wrapping `MudContainer MaxWidth="MaxWidth.Large"` for
`@Body`. Applied via `@layout PublicLayout` on both new pages. `AdminLayout` is
never used here — it assumes an authenticated admin context (permission-gated
nav, user profile menu) that doesn't apply to anonymous readers.

## Output Caching

`AddOutputCache()` registered in `Program.cs` (or the existing Posts feature
composition extension, if flag-gated registration is preferred) with one named
policy, e.g. `"PostsPublic"`, applied via `@attribute
[OutputCache(PolicyName = "PostsPublic")]` on both new page components. Every
cached response is tagged (e.g. tag `"posts"`, plus a per-post tag like
`$"post-{seoUrl}"` on the detail page) so it can be evicted precisely.

**Invalidation:** tag-based eviction, not a time-based TTL as the primary
mechanism (a short TTL as a safety net is fine, but the write side should
actively evict on mutation). `IPostService.UpdateAsync`, `CreateAsync`, and
`DeleteAsync` call `IOutputCacheStore.EvictByTagAsync("posts", ct)` after a
successful save so the list always reflects the latest state, plus
`EvictByTagAsync($"post-{seoUrl}", ct)` for the specific post's detail page.
This keeps the "write-heavy, read-light" philosophy already established for
Liquid pre-rendering consistent for HTTP-level caching too: cache is evicted
exactly when content changes, never guessed at via a timeout.

## Error Handling

- `/posts/{seoUrl}` where the post doesn't exist, or exists but
  `IsCurrentlyActive` is `false` (draft/archived/scheduled/expired) → real
  HTTP 404: set `HttpContext.Response.StatusCode = 404` in
  `OnInitializedAsync` (available under Static SSR) and render a simple "Post
  not found" message. Not a redirect — crawlers and monitoring should see a
  genuine 404, not a 200 with a soft-error message.
- If `Features:PostsEnabled` is `false`, both public routes also return 404,
  consistent with `PostsController`'s existing disabled-flag behavior.

## Out of Scope

- `sitemap.xml` / `robots.txt` generation
- Search or filter UI on the public list — just paged, newest-first
- Related posts, tags, or category navigation
- Social share buttons or Open Graph image generation beyond the meta tags
  already produced by `SeoHead`/`SeoMetadataDto`

## Testing Plan

- Extend `PostServiceTests` with cases for `ActiveOnly = true`: excludes
  Draft/Archived, excludes posts outside their `ValidFrom`/`ValidTo` window,
  includes Published posts with a null window or a window containing "now".
- Razor components: build + manual verification only, consistent with this
  codebase's existing convention (no bUnit is used anywhere in this repo).
  Manual checks: list renders only active posts, detail renders by slug, 404
  on unknown/inactive slug, cache eviction takes effect immediately after an
  admin edit, disabled-flag 404 behavior.
