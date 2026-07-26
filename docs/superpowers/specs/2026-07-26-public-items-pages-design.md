# Public Items Pages — Design Spec

Date: 2026-07-26

## Objective

Expose the existing Items catalog to anonymous visitors via two new pages — a
paginated list of active items at `/items` and a detail page at
`/items/{id}` with an image gallery — mirroring the public Posts pages built
earlier in this branch, but adapted to where Items actually differs from
Posts today.

This is additive: it reuses the existing `Item`/`ItemCategory`/
`ItemMultimedia` domain model and `IItemService`/`IItemMultimediaService`
as-is, plus the shared multimedia components already used by both the admin
Items and Posts pages (`MultimediaUpload`, `MultimediaCarouselDialog`,
`MediaUploadItem`).

## How Items Differs From Posts (and why the design differs accordingly)

Items today is a plain CRUD catalog entity: no `Status`/`ValidFrom`/
`ValidTo`, no `SeoUrl`/slug, no SEO metadata, no `Language`, and — unlike
Posts/LinkedIn — no feature flag (`IItemService` is registered
unconditionally). Each divergence below is a direct consequence of that gap,
confirmed with the user rather than assumed:

- **Active-ness** doesn't exist yet. A new `bool IsActive` is added to both
  `Item` and `ItemCategory`; the public rule is "not deleted, and both the
  item and its category are active."
- **No slug.** The detail page uses `/items/{id}` (the numeric key), not a
  friendly URL — acceptable for a catalog page, unlike an article.
- **No per-item language.** Template labels resolve against the ambient
  request culture (the visitor's own culture cookie), not a per-entity
  language the way Posts' templates do.
- **No publish workflow.** Liquid rendering happens on-the-fly per request
  rather than pre-rendered on save — there's no "this save now makes it
  public" moment to hook, and the existing HTTP output-cache already avoids
  re-rendering on every request for the list page. No `SelectedTemplateId`/
  `PreRenderedLiquidHtml` columns are added to `Item`.
- **No feature flag.** These pages use plain `[Inject] IItemService`, not the
  `ServiceProvider.GetService<T>()` null-check dance Posts uses to degrade a
  disabled feature to 404.

## Data Model Changes

- `Item.IsActive` (`bool`, default `true`) and `ItemCategory.IsActive`
  (`bool`, default `true`) — one new EF migration.
- `ItemDto` gains a computed `IsCurrentlyActive` (`IsActive &&
  Category.IsActive`), mirroring `PostDetailDto.IsCurrentlyActive`'s naming
  so callers check one flag instead of re-deriving the "or its category is
  inactive" rule everywhere.
- `PagedItemRequest.ActiveOnly` (`bool`, default `false`, so the existing
  admin `ItemList` is unaffected) — `ItemService.GetPagedAsync` adds
  `.Include(Category)` and filters on both flags when true, mirroring
  `PostService`'s `ActiveOnly` filter from the Posts work.
- `ItemForm.razor` (admin) gets an "Active" toggle; the item-category admin
  page gets the same for categories.
- Public "not found" rule for the detail page: no such Id, OR
  `!IsCurrentlyActive` — same 404-for-inactive/disabled rule Posts uses for
  drafts, so an inactive item (or an item whose category was disabled)
  can't be viewed by guessing its Id.

## Routes, Rendering, and Caching

| Route | Render mode | Output cache |
|---|---|---|
| `/items` (list) | Static SSR, no `@rendermode` anywhere | Cached (tag-based eviction on item/category writes) |
| `/items/{id}` (detail) | Static SSR overall, **except** the gallery, which is a small `@rendermode="InteractiveServer"` interactive-island child component | Not cached |

The list page is pure read-only content with zero interactivity, so it
stays fully static and cacheable exactly like `/posts`. The detail page
needs a live `MudCarousel` for the gallery — Blazor officially supports
giving a single child component its own interactive render mode inside an
otherwise static page (an "interactive island"), as long as everything
passed into it is plain, JSON-serializable data (here: a list of image URLs
and alt text, never a render fragment). That preserves the detail page's
real HTTP 404 status codes and initial-HTML content for anything without
JavaScript — the same benefit Posts fought for — while still getting a
genuine MudBlazor carousel.

The trade-off, chosen explicitly over a non-interactive CSS gallery: once
the island's live circuit is embedded, the response becomes visitor-specific
(the same mechanism that forced Posts' antiforgery-cookie fix), so
`/items/{id}` is excluded from the output-cache policy rather than fighting
that mechanism again. The list page is unaffected either way.

Implementation-wise, this means two path predicates instead of Posts' single
one: the render-mode switch in `App.razor` treats `/items` and
`/items/{id}` alike (both static-SSR-eligible), while the output-cache
policy's predicate matches `/items` alone.

`PublicLayout` (currently branded/linked only to Posts) is generalized with
nav links to both **Posts** and **Items**, rather than adding a second,
near-duplicate layout.

## Templates and the Gallery Component

- `IItemTemplateRenderer`/`ItemTemplateRenderer` — a new class parallel to
  `PostTemplateRenderer` (same Fluid-based approach: `FluidParser`,
  `TemplateOptions`, a `PhysicalFileProvider` over
  `Templates/Items/*.liquid`), registered unconditionally (Items has no
  feature flag to gate it behind). Deliberately *not* shared/generalized
  with `PostTemplateRenderer` — that renderer is tightly coupled to
  `PostDetailDto`, and forcing a shared abstraction for two call sites right
  now would be premature; revisit only if a third templated feature appears.
- Two fixed templates (no per-item template selection, no `SelectedTemplateId`
  column): `item-card.liquid` (rendered once per item inside the list grid —
  name, price, currency, category, cover image) and `item-detail.liquid`
  (the detail page's informational block — name, description, price,
  category). The gallery is never part of either template's output, since
  Liquid produces a plain HTML string and can't emit a live Blazor
  component.
- `ItemGalleryCarousel` — a small component wrapping `MudCarousel`,
  `@rendermode="InteractiveServer"`, taking `IReadOnlyList<string>` image
  URLs (plus alt text) as its only parameters. Placed in the detail page's
  Razor markup alongside the Liquid-rendered info block, not inside it.

## Error Handling

Same shape as Posts: `/items/{id}` for a missing or inactive item (or an
item whose category is inactive) sets a real HTTP 404 via the
`[CascadingParameter] HttpContext?` mechanism established for the public
Posts pages, rendering a simple "Item not found" message in `PublicLayout`.

## Out of Scope

- Per-item template selection
- SEO meta tags / slug for items (per the `/items/{id}` decision)
- `sitemap.xml` / `robots.txt`
- Search or category filtering on the public list — just paged, matching
  the admin list's default sort

## Testing Plan

- Extend `ItemServiceTests` (or add if it doesn't yet cover this) for
  `ActiveOnly`: excludes inactive items, excludes items whose category is
  inactive, and a regression case confirming the existing admin list (no
  `ActiveOnly`) still sees everything.
- New `ItemTemplateRendererTests`, mirroring `PostTemplateRendererTests`:
  card/detail rendering, missing-template handling, ambient-culture label
  resolution.
- Razor components/pages: build + manual verification only, consistent with
  this codebase's convention (no bUnit). Manual checks: list renders only
  active items (and hides items in inactive categories), detail renders by
  Id, 404 on missing/inactive Id, gallery carousel is genuinely interactive
  (prev/next/swipe work), list page is cached (`Age` header on repeat
  requests) while the detail page is not.
