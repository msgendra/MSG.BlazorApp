# Public Items UX — Category Filter + Template Redesign

Date: 2026-07-26

## Objective

Improve the UX of the two public Items pages added in
`2026-07-26-public-items-pages-design.md`:

1. Add a category filter to `/items`, explicitly called out of scope in that
   prior spec.
2. Redesign `item-card.liquid` and `item-detail.liquid` — currently bare,
   unstyled HTML fragments with no backing CSS — into a responsive,
   polished layout.

This is purely additive to the existing architecture: no new render modes,
no change to the static-SSR/output-cache setup, no conversion of the Liquid
templates to Blazor components (that architecture is intentional — see
"Why Liquid templates stay" below).

## Category Filter

- `PagedItemRequest` gains `int? CategoryId` (Contracts).
- `ItemService.GetPagedAsync` adds `.Where(x => x.CategoryId ==
  request.CategoryId.Value)` when set — applied alongside the existing
  `Search`/`ActiveOnly` filters, before sorting/paging.
- `PublicItemList.razor.cs` adds `[SupplyParameterFromQuery(Name =
  "category")] string? CategoryRaw`, parsed the same defensive way `PageRaw`
  already is. Loads categories via `IItemCategoryService.GetAllAsync()`,
  filtered in the page to `IsActive` (the service itself returns all
  categories, active or not, since it's shared with the admin UI).
- UI: a horizontal, wrap/scroll chip row above the grid — an "All" chip plus
  one per active category — rendered as plain `<a>` links to `/items` and
  `/items?category={id}` respectively, **not** `@onclick`, matching the
  existing `Href`-based pagination buttons (the page has no `@rendermode`
  and runs static SSR). The active chip gets a CSS modifier class by
  comparing the current `CategoryId` to each category's `Id`.
- Selecting a category is a fresh navigation, so it naturally resets to page
  0 (no page param carried over) — no explicit reset logic needed.
- No caching changes: ASP.NET Core's output-cache key includes the full
  query string by default, so `/items?category=5` and `/items?page=2` are
  already distinct cache entries under the existing `"PostsPublic"` policy.
  Confirmed against current ASP.NET Core docs before finalizing this design.

## Template Redesign

**`item-card.liquid`**
- Fixed-aspect-ratio image container (`object-fit: cover`) so grid cells
  stay visually uniform regardless of source image dimensions.
- Category shown as a small tag/badge.
- Name clamped to 2 lines (`-webkit-line-clamp`) to keep card heights even.
- Price rendered as a clear bottom accent (larger weight/size than the rest
  of the card).
- Subtle hover elevation (shadow/translate) for affordance, since the whole
  card is wrapped in a link.

**`item-detail.liquid`**
- Category rendered as a badge (visually consistent with the card's tag).
- Larger title treatment, price highlighted.
- Description constrained to a readable measure (~70ch max-width) rather
  than stretching full-width on large screens.
- Spacing tuned around the existing `ItemGalleryCarousel`, which continues
  to render as a separate interactive island above the Liquid block (Liquid
  output is a plain HTML string and can never contain a live component).

**Both templates**
- `<img loading="lazy" decoding="async">` for perf — there was no attribute
  on the img tags before.

## Stylesheet

- New `wwwroot/css/items-public.css`. Mobile-first; grid columns are still
  driven by the existing `MudGrid`/`MudItem` breakpoints in
  `PublicItemList.razor` (`xs=12 sm=6 md=4`) — this stylesheet only styles
  the card/detail content itself, not the grid.
- Colors reference MudBlazor's CSS custom properties (`--mud-palette-primary`,
  `--mud-palette-text-primary`, etc.) instead of hardcoded hex values, so the
  look inherits the app's theme automatically and needs no brand palette of
  its own.
- Linked via `<HeadContent>` in `PublicItemList.razor` and
  `PublicItemDetail.razor` only — not global, not loaded on `/posts` —
  mirroring the existing `SeoHead.razor` pattern for scoped `<head>`
  injection on public pages.

## Why Liquid Templates Stay (Not Converted to MudBlazor Components)

Unlike Posts (where `PreRenderedLiquidHtml` is user-authored body content),
Items' Liquid templates are fixed system templates that format DB fields
(name/price/category/image) into display HTML — functionally the same
benefit as the email Liquid templates: display/copy changes ship without a
C# code deploy. Converting them to MudBlazor components would work but
throws that benefit away for no gain, since nothing about this redesign
requires client interactivity in the card/detail content itself (only the
gallery does, and it already lives outside the Liquid output).

## Error Handling

- If `GetAllAsync` categories fails, the chip row is simply omitted — no
  error surfaced, consistent with treating the filter as a progressive
  enhancement over the existing paged list.
- A category filter that matches zero items reuses the existing
  `Items.PublicListEmpty` message; no new empty state.

## Out of Scope

- Multi-select category filtering (single category or "All" only).
- Sorting controls on the public list (still defaults to `Name` ascending).
- Any change to `/items/{id}`'s 404 behavior, render mode, or the output
  cache policy's path predicate.

## Testing Plan

- `ItemServiceTests`: new case(s) asserting `CategoryId` narrows
  `GetPagedAsync` results, plus a regression case confirming omitting it
  (existing admin-list callers) still returns everything.
- No bUnit/component tests, consistent with this codebase's existing
  convention for Razor pages (build + manual verification only).
- Manual verification: chip row highlights the active category, filtering
  narrows the grid correctly, "All" clears the filter, cards/detail render
  responsively at mobile/tablet/desktop widths, images lazy-load.
- Build + `dotnet test MSG.BlazorApp.slnx` per the standing project rule.
