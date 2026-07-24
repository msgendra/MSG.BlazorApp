# LinkedIn Posts Page: Links to View Existing Posts on LinkedIn

## 1. Problem

LinkedIn's API only grants self-serve apps write access (`w_member_social`/
`w_organization_social`) — reading a member's or organization's existing
posts back (`r_member_social`/`r_organization_social`) is gated behind
Marketing Developer Platform partner approval, which this app does not
have. `Posts.razor`'s history table therefore only ever shows posts *this
app* published; it cannot show posts made directly on linkedin.com or
through any other tool. Users need a way to actually go look at the real,
complete post history on LinkedIn itself, and to understand why the table
in this app is not that.

## 2. Requirement

On `Posts.razor`, immediately after the title/New-Post header row, add:
1. One line of explanatory text stating the app cannot read back existing
   LinkedIn posts.
2. Up to two links (one per connection type, only shown when that
   connection is currently active) that take the user directly to the real
   post history on linkedin.com, each opening in a new browser tab.

## 3. URL Strategy Per Connection Type

**Organization:** `LinkedInConnection.AuthorUrn` is stored as
`urn:li:organization:{numericPageId}` (see
`LinkedInConnectionService.cs:98`), where `{numericPageId}` is the LinkedIn
Page ID the admin entered when connecting. This numeric ID is a stable,
real identifier — parsing it out of the URN and building
`https://www.linkedin.com/company/{numericPageId}/posts/` is always
accurate for that organization.

**Personal:** `LinkedInConnection.AuthorUrn` is stored as
`urn:li:person:{sub}` (see `LinkedInConnectionService.cs:93`), where
`{sub}` is an opaque OpenID Connect subject identifier — LinkedIn does not
expose the vanity profile name or a usable public profile URL through this
value. There is no way to build a person-specific profile URL from data
this app has. The accepted workaround is LinkedIn's `/in/me/` alias:
`https://www.linkedin.com/in/me/recent-activity/all/` redirects to
whichever LinkedIn account is currently logged into the visiting browser.

This is a known, explicit tradeoff (confirmed with the user): the Personal
link is not guaranteed to show the same person who authorized the
connection — it shows whoever is logged into LinkedIn in that browser
session. In the expected real-world case (the admin operating this app *is*
the person who connected their own LinkedIn account), this is correct. It
is documented as a caveat, not silently glossed over.

## 4. Data Model Change

`LinkedInConnectionDto` (`src/MSG.BlazorApp.Contracts/LinkedIn/LinkedInConnectionDto.cs`)
gains one new field:

```csharp
public string AuthorUrn { get; init; } = string.Empty;
```

This is not a secret (unlike `AccessTokenProtected`/`RefreshTokenProtected`,
which are already excluded from this DTO) — it is a stable identifier
already visible in this app's OAuth redirect flow and needed here purely to
derive the Organization posts URL. `LinkedInConnectionService.GetConnectionsAsync`'s
EF projection adds `AuthorUrn = c.AuthorUrn` — a plain scalar copy, so it
remains SQL-translatable exactly like the other projected fields.

## 5. Posts.razor.cs

Currently resolves only `ILinkedInPostService`. Extended to also resolve
`ILinkedInConnectionService` (same `ServiceProvider.GetService<T>()`
pattern used everywhere else in this feature), and `_featureDisabled` now
requires both services to be non-null — matching `Composer.razor.cs`'s
existing convention of gating on all services the page actually needs.
`OnInitialized` becomes `OnInitializedAsync` (previously synchronous, since
it had nothing to await; now needs `GetConnectionsAsync`).

Two new computed fields populated once during init:
- `_personalConnectionActive` (`bool`) — true if any returned connection
  has `ConnectionType == nameof(LinkedInConnectionType.Personal)` and
  `IsActive == true`.
- `_organizationPostsUrl` (`string?`) — if an active Organization
  connection exists, parse the numeric ID from its `AuthorUrn` (substring
  after the last `:`) and format
  `https://www.linkedin.com/company/{id}/posts/`; otherwise `null`.

## 6. Posts.razor Markup

Inserted directly after the existing header `MudGrid` (title + New Post
button row) and before the `LinkedIn.Composer.HistoryTitle` heading:

```razor
<MudText Typo="Typo.body2" Class="mb-2">@L["LinkedIn.Posts.ReadLimitationNotice"]</MudText>
@if (_personalConnectionActive)
{
    <MudLink Href="https://www.linkedin.com/in/me/recent-activity/all/" Target="_blank" Class="d-block">
        @L["LinkedIn.Posts.ViewPersonalPostsLink"]
    </MudLink>
}
@if (_organizationPostsUrl is not null)
{
    <MudLink Href="@_organizationPostsUrl" Target="_blank" Class="d-block mb-4">
        @L["LinkedIn.Posts.ViewOrganizationPostsLink"]
    </MudLink>
}
```

`Target="_blank"` opens the link in a new browser tab, satisfying the
requirement without a `window.open` JS interop call (MudLink/plain anchor
`target` attribute is sufficient and is the existing convention already
used for `LinkedIn.Composer.ViewOnLinkedIn` in the history table). If
neither connection is active, only the explanatory text renders — no
dangling or broken links.

## 7. Localization

New resx keys (both `SharedResource.resx` and `SharedResource.en-US.resx`):
- `LinkedIn.Posts.ReadLimitationNotice`
- `LinkedIn.Posts.ViewPersonalPostsLink`
- `LinkedIn.Posts.ViewOrganizationPostsLink`

## 8. Out of Scope

- No change to how `AuthorUrn` is generated or stored — only how it is
  exposed (read-only, via the existing DTO projection).
- No attempt to call the LinkedIn API to validate or resolve a vanity
  profile URL — this is explicitly the thing the API cannot do for a
  self-serve app, which is the whole reason this feature exists.
- No change to `Composer.razor` or any other page.
- No persistence of the computed URLs — they are derived at render time
  from data already being fetched.

## 9. Testing

Same convention as the rest of this feature (no Blazor component tests /
no bUnit in this codebase): build success + manual click-through. Manually
verify: with an active Personal connection, the Personal link appears and
opens `linkedin.com/in/me/recent-activity/all/` in a new tab; with an
active Organization connection, the Organization link appears with the
correct numeric Page ID and opens in a new tab; with neither connected,
only the explanatory text shows.
