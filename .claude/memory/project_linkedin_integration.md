---
name: project-linkedin-integration
description: LinkedIn posting integration — Developer Portal setup, OAuth connection flow, config, and known gotchas
metadata:
  type: project
---

LinkedIn integration is fully wired as an isolated, removable feature module (see [[feature-module-removal-guide]] for how the isolation works and how to strip it out of a derived project). It can only **publish** to LinkedIn — it can never read a live feed back, so `LinkedInPost` is a local history table, not a cache of LinkedIn's own data.

**Why:** LinkedIn gates reading a member's/organization's own posts back (`r_member_social` / `r_organization_social`) behind Marketing Developer Platform partner approval — not obtainable for a self-serve app. Only writing posts (`w_member_social` / `w_organization_social`) is self-serve. See `docs/superpowers/specs/2026-07-23-linkedin-integration-design.md` Section 1 for the full rationale.

**How to apply:** Feature flag `Features:LinkedInEnabled` in `appsettings.json` must be `true` for the admin pages, OAuth endpoints, and recurring token-refresh job to activate. Requires a LinkedIn Developer App — the app's Client ID/Client Secret are entered through the admin UI (see below), not config.

## LinkedIn Developer Portal Setup

1. Go to [developer.linkedin.com](https://developer.linkedin.com) → **Create app**. LinkedIn requires the app be associated with a company/organization page (create a minimal one if you don't have one yet — it doesn't have to be the page you'll post to).
2. On the app's **Products** tab, add **both** of these — they are separate products, and requesting scopes from a product you haven't added causes an `unauthorized_scope_error`:
   - **"Sign In with LinkedIn using OpenID Connect"** — grants `openid`/`profile` scopes, used to look up the connecting member's LinkedIn person URN (`urn:li:person:{sub}`) via the OpenID `/userinfo` endpoint.
   - **"Share on LinkedIn"** — grants `w_member_social` (and covers `w_organization_social` for posting as a Page, provided the connecting member is an admin of that Page).
3. On the app's **Auth** tab, add an **Authorized redirect URL** that matches this app's `LinkedIn:RedirectUri` config value **exactly**, including the port — LinkedIn does an exact string match, not a prefix match.
4. Copy the **Client ID** and **Client Secret** from the Auth tab.

## Local Configuration

```json
// appsettings.json — placeholders only, no Client ID/Secret here anymore
"Features": {
  "LinkedInEnabled": true
},
"LinkedIn": {
  "RedirectUri": "https://localhost:7138/linkedin/callback",
  "ApiVersion": ""
}
```

`ApiVersion` can be left empty — `LinkedInApiClient.EffectiveApiVersion` then computes `DateTimeOffset.UtcNow.AddMonths(-2)` in `yyyyMM` format automatically (LinkedIn has no "latest" sentinel for its `LinkedIn-Version` header, and versions deprecate ~12 months after release, so a hardcoded value always eventually goes stale — see the gotcha below). Set an explicit value only to pin a specific tested version.

**`LinkedIn:RedirectUri` must match this project's actual running port from `launchSettings.json`, not a generic placeholder.** This project's `https` profile runs on `7138` (see `Email:AppBaseUrl` in the same `appsettings.json` for the established convention) — a mismatched port here causes LinkedIn to redirect the OAuth callback to a URL nothing is listening on, which surfaces as a silent 404 with no application log at all (the app never even received the request). Always keep `LinkedIn:RedirectUri`'s port in sync with whichever profile you actually run, and keep the Developer Portal's registered redirect URL in sync with both.

## Setting the Client ID / Client Secret (No Longer Config-Based)

`LinkedIn:ClientId`/`LinkedIn:ClientSecret` **no longer exist** as config keys — a full cutover replaced them with per-connection-type, admin-editable storage. Each of Personal and Organization can use a **separate** LinkedIn Developer App (two different Client ID/Secret pairs), not necessarily the same one.

On `/admin/linkedin/connections`, each card now has its own **Client ID** / **Client Secret** fields (gated by `Permission:LinkedIn.Edit`) above the Connect button:
- Client ID is shown in plaintext once saved (it's not secret — LinkedIn's Client ID is visible in the OAuth authorize URL's query string regardless).
- Client Secret is **never** pre-filled or displayed once saved — the field only shows a "●●●● (already set)" / "Not set" placeholder, never the real value. Leaving it blank on Save means "keep the current secret unchanged"; typing a new value overwrites it. This is enforced structurally: `LinkedInCredentialDto` (the only type that ever reaches this page) has no field the secret could occupy — `GetAllAsync` only ever returns a `HasClientSecret` boolean, never the decrypted value. Only `LinkedInConnectionService` (internally, during an actual OAuth call) ever calls `GetSecretsAsync` to decrypt it.
- The Connect button stays disabled until that card has both a Client ID and `HasClientSecret == true`.

Storage: `LinkedInCredential` entity (one row per `ConnectionType`, unique index), `ClientSecretProtected` encrypted via the same `IDataProtector` purpose already used for member OAuth tokens (`MSG.BlazorApp.LinkedIn.Tokens`). See `docs/superpowers/specs/2026-07-23-linkedin-credentials-design.md` for the full design.

## Connecting an Account

Admin-only, at `/admin/linkedin/connections` (`Permission:LinkedIn.View`/`.Add`/`.Delete`/`.Edit`):

1. Enter and save the Client ID/Secret for that connection type first (see above) — Connect stays disabled until this is done.
2. **Personal profile** — click Connect, complete LinkedIn's consent screen. Requests scope `openid profile w_member_social`.
3. **Organization page** — click Connect, enter the numeric LinkedIn Page ID when prompted (visible in the URL of that Page's own admin view, `linkedin.com/company/{id}/admin/`), then complete consent. Requests scope `w_organization_social`.

Each connection type is a single shared, app-wide connection (not per-user) — connecting a second time for the same type overwrites the existing one (`LinkedInConnection.ConnectionType` has a unique index).

## Deleting a Post

The history table's delete button (`Permission:LinkedIn.Delete`) does a **real** LinkedIn-side delete, not just a local cleanup: `ILinkedInPostService.DeleteAsync` calls `DELETE /rest/posts/{urn}` before removing the local `LinkedInPost` row. If the connection is inactive or the LinkedIn call itself fails, the local row is deliberately **kept** (not silently removed) so the failure is visible and the delete can be retried once reconnected — a `Failed`-status row (no `LinkedInPostUrn`, since it was never actually created on LinkedIn) skips the API call entirely and just removes the local row.

**A `404 NOT_FOUND` from LinkedIn's delete endpoint is treated as success, not an error** (`LinkedInApiClient.DeletePostAsync`) — this happens when the post was already removed directly on linkedin.com outside this app, and the local history row should still be cleaned up in that case. This is distinct from LinkedIn's own idempotent-delete guarantee (a repeat delete via *our own* API call returns 204, not 404) — 404 specifically means the post is gone through some other path.

## Gotchas

**`426 NONEXISTENT_VERSION` / "Requested version {X} is not active"`** — the `LinkedIn-Version` header was a stale hardcoded date (LinkedIn deprecates versions ~12 months after release, and there is no "latest" value it accepts). Fixed by leaving `LinkedIn:ApiVersion` empty in config, which makes `LinkedInApiClient.EffectiveApiVersion` compute a safe recent version (`UtcNow.AddMonths(-2)`) automatically instead of requiring a manual bump. If you ever see this error again, it means an explicit `LinkedIn:ApiVersion` override was set in config and has since expired — clear it back to `""`.

**`unauthorized_scope_error` for `openid`** — the Developer App is missing the "Sign In with LinkedIn using OpenID Connect" product (see setup step 2). LinkedIn rejects the *entire* scope request if any single scope in it isn't authorized for the app — there is no partial grant.

**Access tokens last 60 days; refresh tokens are not guaranteed.** LinkedIn's programmatic refresh tokens (365-day validity) are only reliably issued to apps LinkedIn has separately approved for that capability — a plain self-serve app may not get one. The daily `LinkedInTokenRefreshJob` handles both cases: if a connection has no usable refresh token (or the refresh call itself fails), it flips `IsActive = false` rather than crashing, and the Connections page shows a "Reconnect Required" banner. This is expected behavior, not a bug, if a connection needs re-authorizing every ~60 days.

**No live post history.** `LinkedInPost` rows are only ever written when *this app* publishes something — there is no background sync pulling in posts made directly on linkedin.com or through any other tool. See the design spec for why.

**Errors from the OAuth callback are logged, not silently swallowed** — `src/MSG.BlazorApp.Web/Extensions/LinkedInEndpointExtensions.cs`'s `/linkedin/callback` handler logs LinkedIn's `error`/`error_description` query params (when present) and `HandleCallbackAsync`'s failure message via `ILogger<Program>`. Check the app logs first when a connection attempt fails.

## Key Files

| File | Purpose |
|---|---|
| `src/MSG.BlazorApp.Domain/Entities/LinkedIn/` | `LinkedInConnection`, `LinkedInPost` entities + `LinkedInConnectionType`/`LinkedInPostStatus` enums |
| `src/MSG.BlazorApp.Application/Features/LinkedIn/` | `ILinkedInApiClient`, `ILinkedInConnectionService`, `ILinkedInPostService` + supporting records |
| `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInApiClient.cs` | The only place that calls LinkedIn's real HTTP API |
| `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInConnectionService.cs` | OAuth callback handling, token encryption (Data Protection API), refresh logic; looks up per-type credentials via `ILinkedInCredentialService` before every OAuth call |
| `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInCredentialService.cs` | Admin-editable Client ID/Secret storage per connection type — `GetAllAsync` never decrypts the secret (only a `HasClientSecret` bool), only `GetSecretsAsync` does, and that's Application-internal only |
| `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInPostService.cs` | Batch publish (sequential, one `LinkedInPost` row per connection), paged history read |
| `src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/LinkedInTokenRefreshJob.cs` | Hangfire recurring job, registered daily in `RecurringJobsSetup.cs` |
| `src/MSG.BlazorApp.Web/Extensions/LinkedInEndpointExtensions.cs` | `/linkedin/connect/{type}` and `/linkedin/callback` minimal-API endpoints |
| `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Connections.razor` | Admin page — connect/disconnect/reconnect UI |
| `src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/Composer.razor` | Admin page — publish form + history table |

## Tests

- `tests/MSG.BlazorApp.Tests/Features/LinkedIn/` — `LinkedInApiClientTests` (fake `HttpMessageHandler`, no real network calls), `LinkedInConnectionServiceTests`, `LinkedInCredentialServiceTests` (real encrypt/decrypt round-trips via `EphemeralDataProtectionProvider`; the undecryptable-secret test deliberately uses two *distinct* provider instances so it's a genuine cross-key-ring failure, not an accidental round-trip), `LinkedInPostServiceTests`, `LinkedInTokenRefreshJobTests`, `InfrastructureLinkedInFeatureExtensionsTests`
- `tests/MSG.BlazorApp.Tests/Persistence/LinkedInPersistenceTests.cs` — EF entity round-trip; the unique-index test asserts against EF model *metadata* rather than a live constraint violation, since EF Core's InMemory provider does not enforce unique indexes on non-key properties at runtime (only the primary key)
- `tests/MSG.BlazorApp.Tests/Validators/CreateLinkedInPostRequestValidatorTests.cs`, `tests/MSG.BlazorApp.Tests/Permissions/AppFeaturesTests.cs`
- No Blazor component tests exist anywhere in this codebase (no bUnit) — the two admin pages are verified by build success + manual click-through only, consistent with every other page in this project.
