# LinkedIn Integration — Design Spec

**Date:** 2026-07-23
**Status:** Approved
**Scope:** OAuth connection to LinkedIn (Personal profile + Organization page), publishing posts (text, article link, image) via the LinkedIn Posts API, and a local publish-history record — implemented as an isolated, removable "feature module" for use as a project template.

---

## 1. Why a Local System of Record (Not a Live Feed)

LinkedIn's API splits sharply between:

- **`w_member_social`** (create posts) — self-serve via the "Share on LinkedIn" product. No approval process.
- **`r_member_social`** / **`r_organization_social`** (read back posts) — explicitly documented by LinkedIn as **restricted, private permissions** gated behind Marketing Developer Platform / Community Management API partner review. Not obtainable for a self-serve app.

Consequence: this integration can **publish** to LinkedIn but cannot query LinkedIn for "what have I posted." Instead, every publish action writes a row to our own `LinkedInPost` table (content sent, returned post URN, status). "Listing the posts" means listing our own publish history, with a link out to view the live post on LinkedIn (`https://www.linkedin.com/feed/update/{urn}`).

Also relevant: **programmatic refresh tokens are only guaranteed to approved partners** (LinkedIn docs: "available for a limited set of partners"). A self-serve app's access token (60-day lifetime) may or may not come with a usable refresh token. The design must degrade gracefully to "reconnect required" rather than assume silent auto-refresh always works.

---

## 2. Architecture & Feature Isolation

Follows the existing `Domain ← Contracts ← Application ← Infrastructure ← Web` rule. Every LinkedIn-specific file lives under a `Features/LinkedIn/` (or `LinkedIn/`) folder per layer, so the whole feature can be deleted from a derived project without touching unrelated code:

```
src/MSG.BlazorApp.Domain/Entities/LinkedIn/
    LinkedInConnection.cs
    LinkedInPost.cs
    LinkedInConnectionType.cs      (enum: Personal, Organization)
    LinkedInPostStatus.cs          (enum: Published, Failed)

src/MSG.BlazorApp.Contracts/LinkedIn/
    LinkedInConnectionDto.cs
    LinkedInPostDto.cs
    CreateLinkedInPostRequest.cs

src/MSG.BlazorApp.Application/Features/LinkedIn/
    ILinkedInConnectionService.cs
    ILinkedInPostService.cs
    ILinkedInApiClient.cs
    CreateLinkedInPostRequestValidator.cs

src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/
    LinkedInSettings.cs
    LinkedInApiClient.cs
    LinkedInConnectionService.cs
    LinkedInPostService.cs
    LinkedInTokenRefreshJob.cs
    Persistence/LinkedInConnectionConfiguration.cs
    Persistence/LinkedInPostConfiguration.cs
    InfrastructureLinkedInFeatureExtensions.cs   → AddLinkedInFeature(services, configuration)

src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/
    Connections.razor(.cs)
    Composer.razor(.cs)
src/MSG.BlazorApp.Web/Extensions/
    LinkedInEndpointExtensions.cs                → MapLinkedInEndpoints(app)
```

### Feature Flag

`appsettings.json`:

```json
"Features": {
  "LinkedIn": {
    "Enabled": false
  }
}
```

`InfrastructureServiceExtensions.AddInfrastructureServices()` and `Program.cs`'s endpoint mapping each get one conditional line:

```csharp
if (configuration.GetValue<bool>("Features:LinkedIn:Enabled"))
{
    services.AddLinkedInFeature(configuration);   // Infrastructure
    app.MapLinkedInEndpoints();                   // Web
}
```

The nav menu item is wrapped the same way, reading the flag via injected `IConfiguration` — identical to the existing `Features:EnableRegistration` pattern.

**Two levers, two purposes:**
- **Flag off** — code stays in the project, feature is dormant (DI/endpoints/nav never register). Use when a derived project might want it later.
- **Folder deleted** — physical removal for a derived project that will never use it: delete the four `Features/LinkedIn` folders, delete the two `LinkedInConnections`/`LinkedInPosts` `DbSet` lines (and their `IEntityTypeConfiguration` files) from `AppDbContext`, delete the two conditional blocks above, drop the migration. No other feature depends on these types.

---

## 3. Data Model

```csharp
// Domain/Entities/LinkedIn/LinkedInConnection.cs
public class LinkedInConnection : AuditableEntity
{
    public int Id { get; set; }
    public LinkedInConnectionType ConnectionType { get; set; }   // Personal | Organization
    public string AuthorUrn { get; set; } = string.Empty;        // urn:li:person:xxx | urn:li:organization:xxx
    public string DisplayName { get; set; } = string.Empty;
    public string AccessTokenProtected { get; set; } = string.Empty;
    public string? RefreshTokenProtected { get; set; }
    public DateTimeOffset AccessTokenExpiresAt { get; set; }
    public DateTimeOffset? RefreshTokenExpiresAt { get; set; }
    public string Scopes { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;                   // false = needs reconnect
}

// Domain/Entities/LinkedIn/LinkedInPost.cs
public class LinkedInPost : AuditableEntity
{
    public int Id { get; set; }
    public int LinkedInConnectionId { get; set; }
    public LinkedInConnection LinkedInConnection { get; set; } = null!;
    public string Commentary { get; set; } = string.Empty;
    public string? ArticleUrl { get; set; }
    public string? ImagePath { get; set; }                       // local copy under wwwroot/uploads/LinkedIn/
    public string? LinkedInPostUrn { get; set; }
    public LinkedInPostStatus Status { get; set; }                // Published | Failed
    public string? ErrorMessage { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
}
```

`LinkedInPost` has a **required** FK to `LinkedInConnection` (not soft-deletable in v1 — disconnect deactivates via `IsActive`, it does not delete the row), so no `HasQueryFilter` matching concern applies here.

One `LinkedInPost` row is created **per connection targeted** by a single publish action — publishing to both Personal and Organization at once produces two independent rows, each with its own status, so history reflects exactly what happened on each target.

---

## 4. OAuth Connection Flow

Admin-only, `/admin/linkedin/connections`, `[Authorize(Roles = "Admin")]`.

1. Admin clicks **Connect Personal Profile** (scope `openid profile w_member_social`) or **Connect Company Page** (scope `w_organization_social`; a dialog first asks for the numeric LinkedIn Page ID, found in that page's own admin URL — avoids requesting the extra `rw_organization_admin` scope purely to look up the org's own ID via the ACL API).
2. `GET /linkedin/connect/{type}` (mapped by `LinkedInEndpointExtensions`) builds the LinkedIn authorize URL — `client_id`, `redirect_uri`, `scope`, and a signed `state` value carrying an anti-forgery token + connection type (+ org id for Organization) — and issues a 302 to `https://www.linkedin.com/oauth/v2/authorization`.
3. LinkedIn redirects back to `GET /linkedin/callback?code=...&state=...`. The endpoint validates `state`, exchanges the code via `POST https://www.linkedin.com/oauth/v2/accessToken` (`grant_type=authorization_code`), and:
   - **Personal:** calls the OpenID `/userinfo` endpoint for a display name.
   - **Organization:** builds `urn:li:organization:{id}` from the id carried in `state`.
4. `LinkedInConnectionService` encrypts both tokens via `IDataProtection` (`CreateProtector("LinkedIn.Tokens")` — this project's existing secrets-at-rest mechanism, not a new one) and upserts the `LinkedInConnection` row, then redirects to the Connections page with a success/error flag for a snackbar message.

### Token Refresh

A daily Hangfire recurring job, `LinkedInTokenRefreshJob`, refreshes any `IsActive` connection whose `AccessTokenExpiresAt` is within 5 days **and** has a non-expired `RefreshTokenProtected`. On refresh failure, or when no refresh token was ever issued, it sets `IsActive = false`.

`LinkedInPostService` checks `IsActive` **before** calling the LinkedIn API — a stale connection fails fast with `LinkedIn.Errors.ReconnectRequired` instead of a confusing API error, and the Connections page shows a "Reconnect" banner for that connection.

---

## 5. Publish Flow

`ILinkedInPostService.PublishAsync(CreateLinkedInPostRequest)` — iterates the requested `ConnectionIds` **sequentially** (not parallel, to stay clear of LinkedIn rate limits):

1. Decrypt the connection's access token; if `IsActive == false`, short-circuit with a Fail result for that target (no API call attempted).
2. If an image is attached: `POST /rest/images?action=initializeUpload` (with the connection's `author` URN) → `PUT` the raw bytes to the returned `uploadUrl` → use the returned image URN in the post body. A local copy is also saved under `wwwroot/uploads/LinkedIn/{postId}/` — same convention as Items/ItemCategories media — so the History page can render a thumbnail without depending on LinkedIn's asset URLs.
3. `POST https://api.linkedin.com/rest/posts` with headers `Authorization: Bearer {token}`, `LinkedIn-Version: {YYYYMM}`, `X-Restli-Protocol-Version: 2.0.0`, and body `author`, `commentary`, `visibility: PUBLIC`, `lifecycleState: PUBLISHED`, `distribution.feedDistribution: MAIN_FEED`, plus the image or article content block. (Image content shape — `content.media.id` — is confirmed from the Posts/Images API reference; the exact article-embed field names are finalized against the same reference during implementation.)
4. On success, read the `x-restli-id` response header for the post URN and persist a `LinkedInPost` row with `Status = Published`. On failure, persist `Status = Failed` with the error message and **continue to the next connection** — one failing target must not abort the batch.
5. Returns `ServiceResult<List<LinkedInPostDto>>` — one entry per connection attempted, so the UI shows an independent success/failure per target.

All HTTP calls check `response.IsSuccessStatusCode` explicitly and log the response body on failure (same convention as `SendGridEmailProvider`), rather than relying on `EnsureSuccessStatusCode`, since LinkedIn's error responses carry a useful `message` field worth logging.

`ILinkedInApiClient` is implemented via a named `HttpClient` registered through `AddHttpClient` (the first use of `IHttpClientFactory` in this codebase) with base address `https://api.linkedin.com` and default headers.

---

## 6. UI

### Connections Page (`/admin/linkedin/connections`)

Two `MudCard`s (Personal, Organization), each showing: Not Connected / Connected as "{DisplayName}" (expires in N days) / Reconnect Required, with a Connect / Disconnect / Reconnect button. Disconnect sets `IsActive = false` (soft deactivate) rather than deleting the row, so past `LinkedInPost` rows still resolve a connection display name.

### Composer Page (`/admin/linkedin/composer`)

`MudTextField` (multiline, 3000-char counter) for commentary, optional article URL field, optional single-image `MudFileUpload`, and a target picker showing only currently-active connections. Uses `OnValidSubmit` — no `MustAsync` validators are needed here (length, URL format, "at least one target" are all synchronous), so this page does not need the `OnSubmit` + manual-`ValidateAsync` pattern reserved for async validators. On submit, shows the per-target result (success/error) inline, per the batch result from Section 5.

### Post History

A `MudTable` with `ServerData` (server-side pagination, per project standard) — columns: Connection, Commentary excerpt, Status, Published At, "View on LinkedIn" link. `GetPostsAsync` uses `AsNoTracking()` and rethrows `OperationCanceledException`, per the existing list-page convention.

### Localization

New resx keys under `LinkedIn.*` in both `es` and `en-US` resource files (e.g. `LinkedIn.Connections.ConnectPersonal`, `LinkedIn.Composer.CommentaryLabel`, `LinkedIn.Errors.ReconnectRequired`), with `[Display(Name = "LinkedIn.Composer.CommentaryLabel")]` on `CreateLinkedInPostRequest.Commentary` for the FluentValidation display-name resolver.

---

## 7. Settings

```csharp
// Infrastructure/Features/LinkedIn/LinkedInSettings.cs
public class LinkedInSettings
{
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
    public string ApiVersion { get; set; } = string.Empty;   // LinkedIn-Version header, format YYYYMM
}
```

```json
"LinkedIn": {
  "ClientId": "",
  "ClientSecret": "",
  "RedirectUri": "https://localhost:5001/linkedin/callback",
  "ApiVersion": "202507"
}
```

`ClientSecret` is empty in `appsettings.json` — supplied via User Secrets in development, environment variables in production, per the project's existing data-privacy rules.

---

## 8. Error Handling

| Level | Policy |
|---|---|
| `LinkedInApiClient` | Checks `IsSuccessStatusCode` explicitly, logs response body on failure, throws `LinkedInApiException` with the parsed message |
| `LinkedInPostService` | Catches failures per connection, persists a `Failed` row, continues the batch — never throws to the UI |
| `LinkedInConnectionService` / OAuth callback | `ServiceResult` pattern; callback endpoint redirects with an error flag on failure rather than surfacing a raw exception page |
| List reads (`GetPostsAsync`) | `AsNoTracking()`; rethrows `OperationCanceledException` per existing `MudTable.ServerData` convention |
| Token refresh job | Failure deactivates the connection (`IsActive = false`) rather than retrying indefinitely; visible in the `/jobs` dashboard |

---

## 9. Testing

| Subject | Approach |
|---|---|
| `CreateLinkedInPostRequestValidator` | Unit — commentary length/required, URL format, "at least one connection selected" |
| `LinkedInConnectionService` | Unit — token encrypt/decrypt round-trip, refresh-needed detection, `IsActive` flip on failed/missing refresh (via the existing `TestDbContextFactory` pattern) |
| `LinkedInPostService` | Unit — multi-target batch with one success + one failure (both persisted, batch doesn't abort early), reconnect-required short-circuit |
| `LinkedInApiClient` | Unit — fake `HttpMessageHandler` asserting request shape (headers, body) and correct handling of non-2xx responses; no real LinkedIn API calls |
| `LinkedInTokenRefreshJob` | Unit — only connections within the expiry window are refreshed; deactivates on failure |

All unit tests live in `tests/MSG.BlazorApp.Tests/`, using the existing Moq + FluentAssertions pattern. Build and full test suite (`dotnet build MSG.BlazorApp.slnx`, `dotnet test MSG.BlazorApp.slnx`) reported before the feature is considered done, per project convention.

---

## 10. NuGet Packages

| Package | Project | Purpose |
|---|---|---|
| *(none new — `HttpClient` via `IHttpClientFactory` is built into `Microsoft.Extensions.Http`, already an implicit ASP.NET Core dependency)* | `Infrastructure` | Raw REST calls to LinkedIn — no official .NET SDK exists (only Python/PHP clients) |

---

## 11. Out of Scope

- Reading back a live feed from LinkedIn (blocked by `r_member_social`/`r_organization_social` partner-only access — see Section 1)
- Applying for LinkedIn Marketing Developer Platform / Community Management API partnership
- Per-user LinkedIn connections (v1 is a single shared app-wide connection per type, not tied to an `ApplicationUser`)
- Publishing existing app content (Items, ItemCategories) to LinkedIn automatically — v1 is a standalone composer only
- Video posts, document posts, multi-image carousel posts
- Editing or deleting a post after publishing (LinkedIn's API supports this, but it's not part of v1)
- Organization page discovery via the ACL API (`rw_organization_admin`) — v1 requires manual entry of the numeric Page ID
- Parallel/batched publishing across connections (v1 is sequential to respect rate limits)
