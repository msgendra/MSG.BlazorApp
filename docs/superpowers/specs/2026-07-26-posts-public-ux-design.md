# Public Posts UX — List Redesign, Template Redesign, Gallery, SEO

Date: 2026-07-26

## Objective

Bring the Posts public pages up to the same standard as the just-shipped
Items public UX work (`2026-07-26-items-public-ux-design.md`):

1. Redesign the `/posts` list card (`PostViewer.razor`'s `Card` case) —
   responsive, uniform card heights, hover affordance.
2. Redesign the two Post Liquid templates (`default.liquid`,
   `post-with-gallery.liquid`): `default` shows the main media then the
   text; `post-with-gallery` shows an interactive carousel instead.
3. Add on-page SEO to both templates: correct heading hierarchy, semantic
   `<time>`/`<figure>` elements, and JSON-LD `BlogPosting` structured data.

This is additive to the existing architecture: no new render modes, no
change to how/when `PreRenderedLiquidHtml` is generated (still baked at
save time by `PostTemplateRenderer`, unchanged trigger), no change to
`PostService`'s pagination/active-only logic.

## Pre-existing Bug Fixed As Part Of This Work: Duplicate Title/Author

`PostViewer.razor`'s `Detail` case currently renders its own `Title`/`By
{Author}` (`MudText` elements) **unconditionally**, then renders
`PreRenderedLiquidHtml` — which itself contains `<h1>{{ post.title }}</h1>`
and an author line. Whenever a post has a template selected, title and
author each appear twice. Fix: the Blazor-side title/author `MudText`s
render **only** when `PreRenderedLiquidHtml` is empty (the raw-`ContentHtml`
fallback path, which has no title of its own). When a template is active,
the Liquid template's own `<h1>`/meta fully own that display. This costs
nothing on the admin side — `PostEditor`'s live template-preview pane
already only ever shows the raw Liquid output, never the Blazor chrome
around it.

Consequence: the Liquid templates' own wrapper changes from `<article
class="post">` to `<div class="post-detail">`, since `PostViewer.razor`'s
`Detail` case already provides the single outer `<article>` for the page
— keeping the template's own `<article>` would nest two `<article>`
elements, which is redundant and works against clean semantics.

## List Card Redesign (`PostViewer.razor`, `Card` case)

Current state: bare `MudCard`, `MudCardMedia Height="160"` only when
`FeaturedImage` is set (no fallback space, so cards visually jump when
some have images and some don't), no flex-column sizing (card heights
vary with description length across a grid row), no hover affordance
despite the whole card being a link.

Redesign: swap `MudCardMedia` for a plain `<img>` inside a
`post-card__media` div (fixed aspect-ratio, `object-fit: cover`,
`loading="lazy"`) that renders even with no image (empty div, same
reserved space, consistent card heights) — mirroring `item-card__image`
from the Items work. Add `post-card`/`post-card__body` classes for
flex-column layout (meta chips pinned to the bottom via `margin-top:
auto`) and hover elevation, styled via the same `--mud-palette-*`/
`--mud-elevation-*` CSS custom properties `items-public.css` already
established as this app's pattern.

## Template Redesign

**`default.liquid`** — title, meta (author + `<time>` published date),
`post.main_media` as a single hero image inside a `<figure>`/`<figcaption>`,
then `content_html`. The old unconditional `media-gallery` loop (every
image in a plain grid) is removed — `default` is explicitly the
single-hero-image template per this spec's brief.

**`post-with-gallery.liquid`** — title, meta, `content_html`. No hero
image and no static image loop in the Liquid output at all: a new
`PostGalleryCarousel` component (a direct structural copy of
`ItemGalleryCarousel` — `MudCarousel`, its own `@rendermode
="InteractiveServer"` interactive island, `IReadOnlyList<string>
ImageUrls`/`string AltText` parameters) renders in `PostViewer.razor`
just before the Liquid HTML block, gated on:
```csharp
string.Equals(Detail.SelectedTemplateId, "post-with-gallery", StringComparison.OrdinalIgnoreCase)
    && GalleryImageUrls.Count > 0
```
`GalleryImageUrls` is a new computed property on `PostViewer`, identical
in shape to `PublicItemDetail`'s: `Detail.Multimedia` filtered to
`MediaType.Image`, ordered `IsPrimary desc, DisplayOrder asc`. If a post
has `post-with-gallery` selected but zero images, no carousel renders and
the page shows meta + content only — an accepted degenerate case (the
admin's responsibility to pick a template that matches their content, same
trust-the-editor stance the rest of this feature already takes).

Both templates keep `main_media`/`multimedia` available in the Liquid
model unchanged (`PostTemplateRenderer` still computes them) — only
`post-with-gallery.liquid`'s own *use* of `main_media` for a visual hero
image is dropped, since the carousel's first slide (ordered by
`IsPrimary`) already covers that.

## SEO: Semantic HTML + JSON-LD

**Semantic HTML** (both templates):
- Single `<h1>` per rendered template (the duplication fix above already
  guarantees this at the page level).
- `<header class="post-detail__header">` wraps the title + meta block —
  standard HTML5 sectioning for an article's own byline block.
- `<time datetime="...">` for the published date instead of a plain
  `<span>`. The `datetime` attribute needs a real ISO-8601 value, which
  Fluid's `date` filter isn't a reliable source for (no confirmed `%z`
  timezone-offset support) — `PostTemplateRenderer` computes it directly
  in C# (`post.CreatedAt.ToString("o")`) and exposes it as
  `post.created_at_iso`, a plain string the template drops straight into
  the attribute with no Liquid-side date math.
- `<figure>`/`<figcaption>` around `default.liquid`'s hero image (caption
  from `main_media.title`, i.e. the multimedia item's `Name`, omitted
  when blank).
- No new markup duplicates what `SeoHead.razor` already emits into
  `<head>` (meta description, canonical link, OG tags) — those keep
  working exactly as before, unconditionally, regardless of which
  template (if any) is selected. This spec explicitly does **not** touch
  `SeoHead.razor` or `Seo.OgImageUrl`'s fallback behavior (see Out of
  Scope) — mixing meta-tag-level SEO ownership between two places would
  make the two mechanisms harder to reason about for no benefit.

**JSON-LD structured data** — one `BlogPosting` object per rendered page,
embedded as `<script type="application/ld+json">{{ post.seo.structured_data
| json | raw }}</script>` inside both templates. Built entirely in
`PostTemplateRenderer` as a `Dictionary<string, object?>` (not an anonymous
type — anonymous types can't carry `@`-prefixed JSON keys like `@context`/
`@type`/`@id`, but a dictionary's string keys aren't restricted to valid
C# identifiers) so `System.Text.Json` — which Fluid's built-in `json`
filter uses internally — serializes it correctly in one shot instead of
hand-building JSON syntax inside Liquid:

```csharp
{
  "@context": "https://schema.org",
  "@type": "BlogPosting",
  "headline": post.Title,
  "description": post.Seo.MetaDescription (falls back to post.ShortDescription when empty),
  "image": <absolute URL, see below> (omitted/null if there's no image at all),
  "author": { "@type": "Person", "name": post.Author },
  "datePublished": post.CreatedAt.ToString("o"),
  "mainEntityOfPage": { "@type": "WebPage", "@id": <canonical URL, see below> }
}
```

`| json | raw` mirrors this codebase's existing, tested pattern for
`content_html | raw` (Fluid HTML-encodes every `{{ }}` output by default;
`raw` is the documented way to opt a value out of that, and is required
here too or `<`/`>`/`&` inside the serialized JSON would get corrupted
into HTML entities).

**Absolute URLs** — JSON-LD's `image`/`mainEntityOfPage.@id` should be
fully-qualified, not site-relative. `PostTemplateRenderer` gains a small
`ToAbsoluteUrl(string?)` helper (empty/already-`http(s)`-prefixed values
pass through unchanged; otherwise prefixed with the configured base URL).
For the base URL itself: this codebase already has exactly one
site-base-URL setting, `EmailSettings.AppBaseUrl` — originally added for
email, but already reused as a general "this app's public base URL" by
`AuthService`/`UserService` when building the password-reset link users
click from their browser (not just email body text). `PostTemplateRenderer`
takes a new `IOptions<EmailSettings>` dependency and reuses the same
value rather than introducing a second, redundant setting.

- **Canonical URL**: `post.Seo.CanonicalUrl` if the admin set one,
  otherwise `{AppBaseUrl}/posts/{post.SeoUrl}` (matches
  `PublicPostDetail`'s actual route).
- **Image URL**: `post.Seo.OgImageUrl` if set (made absolute via the
  helper), otherwise the post's `main_media.url` (also made absolute);
  omitted from the JSON-LD object entirely if neither exists.
- **Description**: `post.Seo.MetaDescription` if set, otherwise
  `post.ShortDescription`.

These three computed values (`description`, `canonicalUrl`, `imageUrl`) are
plain C# locals used only to build `structured_data` — no template today
needs `description`/`canonical_url` as standalone Liquid fields, so per
YAGNI they aren't exposed separately. `post.seo` exposes exactly one
member, `structured_data` (the full object above) — a new anonymous `seo`
object on the existing `postModel`, registered with `MemberAccessStrategy`
the same way `labels` already is.

## Stylesheet

New `wwwroot/css/posts-public.css`, same conventions as `items-public.css`
(mobile-first, `--mud-palette-*`/`--mud-elevation-*`/`--mud-default-borderradius`
custom properties, no hardcoded colors). Linked via `<HeadContent>` on
`PublicPostList.razor` and `PublicPostDetail.razor` only — not global, not
loaded on `/items`.

## Files Touched

| File | Change |
|---|---|
| `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateRenderer.cs` | Add `created_at_iso`, `seo.structured_data` to the Liquid model; `ToAbsoluteUrl` helper; new `IOptions<EmailSettings>` dependency |
| `src/MSG.BlazorApp.Infrastructure/Templates/Posts/default.liquid` | Redesigned: header+meta, `<time>`, hero image in `<figure>`, content, JSON-LD |
| `src/MSG.BlazorApp.Infrastructure/Templates/Posts/post-with-gallery.liquid` | Redesigned: header+meta, `<time>`, content, JSON-LD — no hero/gallery markup (carousel replaces it) |
| `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostGalleryCarousel.razor` + `.razor.cs` | New — structural copy of `ItemGalleryCarousel` |
| `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor` + `.razor.cs` | `Card` case restyled; `Detail` case: conditional title/author, carousel gating, new `GalleryImageUrls` property |
| `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor` | `<HeadContent>` stylesheet link |
| `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor` | `<HeadContent>` stylesheet link |
| `src/MSG.BlazorApp.Web/wwwroot/css/posts-public.css` | New |

## Error Handling

- No image anywhere on a post: `default.liquid` simply omits the
  `<figure>` block (existing `{% if post.main_media %}` guard, unchanged
  condition); `post-with-gallery.liquid` shows no carousel (existing
  `GalleryImageUrls.Count > 0` guard on the Blazor side).
- No `Seo.MetaDescription`/`ShortDescription`/`Seo.OgImageUrl`/main media
  at all: JSON-LD still serializes validly — `description` falls back to
  an empty string (schema.org doesn't require it), `image` key is omitted
  via a null check before adding it to the dictionary.

## Out of Scope

- `SeoHead.razor`'s own `Seo.OgImageUrl` fallback behavior (it still only
  emits `og:image` when the admin explicitly set one) — noted as a
  possible follow-up, not part of this spec.
- Multi-select or additional post templates beyond the existing two.
- Any change to how/when `PreRenderedLiquidHtml` gets (re)computed
  (`PostService` create/update flow) — still admin-triggered via
  `PostEditor`'s "Refresh preview"/save, unchanged.
- Microdata (`itemprop`) attributes alongside JSON-LD — Google's guidance
  is to pick one structured-data mechanism, not both; this spec uses
  JSON-LD only.

## Testing Plan

- `PostTemplateRendererTests` (uses its own temp `.liquid` files, verified
  unaffected by editing the production files): new cases for
  `created_at_iso` format, `seo.structured_data` containing the right
  `@type`/`headline`/`datePublished`, canonical-URL fallback
  (`Seo.CanonicalUrl` set vs. falls back to `{AppBaseUrl}/posts/{slug}`),
  image-URL fallback (`Seo.OgImageUrl` set vs. falls back to
  `main_media.url` vs. omitted when neither exists), and
  `ToAbsoluteUrl` passing already-absolute URLs through unchanged.
- No bUnit/component tests, consistent with this codebase's existing
  convention — build + manual browser verification for `PostViewer.razor`,
  `PostGalleryCarousel`, and the two Razor pages.
- Manual verification: list cards render at uniform height with hover
  elevation; `default`-templated post shows one hero image then text, no
  duplicate title; `post-with-gallery`-templated post shows the carousel
  (arrows/bullets working) and no duplicate title, no leftover static
  image grid; view page source confirms exactly one `<h1>`, a valid
  `<script type="application/ld+json">` block (parses as JSON, correct
  `@type`/fields), and `SeoHead`'s existing `<head>` tags are unaffected;
  build + `dotnet test MSG.BlazorApp.slnx`.
