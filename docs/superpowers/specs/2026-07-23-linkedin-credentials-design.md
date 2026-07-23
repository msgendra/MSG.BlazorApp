# LinkedIn App Credentials — Design Spec

**Date:** 2026-07-23
**Status:** Approved
**Scope:** Admin-editable ClientId/ClientSecret per LinkedIn connection type (Personal, Organization), replacing the static `appsettings.json`/user-secrets configuration. The Client Secret is never displayed back to the browser once saved, by construction (no DTO ever carries it).

---

## 1. Why Not Reuse the Existing Parameters/Email Pattern

This app already has an "admin-configurable settings with encrypted secrets" feature (`IParameterService`, used for SMTP/SendGrid settings). It does not fit here: `GetEmailSettingsAsync` decrypts and returns secrets in plaintext to the Blazor page on every load — the actual password/API key sits in the page's bound model and the DOM, only visually masked via `InputType.Password`. This project's requirement for LinkedIn is stricter: the Client Secret must never be transmitted to the browser in any form after it's saved. That rules out reusing `ParameterService`'s read path unmodified; a new service is needed whose "get" side only ever returns a `HasClientSecret` boolean, never a value.

## 2. Why Not Store Credentials on `LinkedInConnection`

`LinkedInConnection.IsActive` already carries a specific meaning: "was connected once via OAuth, currently needs reconnecting" (row exists, `IsActive = false`) vs. "never connected" (no row at all) — the Connections page distinguishes these two states today. Storing admin-configured Client credentials on the same row (which is only ever created after a successful OAuth callback) would force a third state — "credentials configured, OAuth never attempted" — into a boolean that doesn't have room for it, and would conflate two independent lifecycles: an admin rotating a Client Secret should not touch a member's connection tokens, and disconnecting/reconnecting a member should not require re-entering credentials.

## 3. Data Model

```csharp
// Domain/Entities/LinkedIn/LinkedInCredential.cs
public class LinkedInCredential : AuditableEntity
{
    public int Id { get; set; }
    public LinkedInConnectionType ConnectionType { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string? ClientSecretProtected { get; set; }
}
```

EF configuration (inline in `AppDbContext.OnModelCreating`, matching existing convention): `ToTable("LinkedInCredentials")`, `HasIndex(c => c.ConnectionType).IsUnique()` — one credential set per connection type, mirroring `LinkedInConnection`'s own unique index. `ClientId` and `ClientSecretProtected` get reasonable `HasMaxLength` values (200 and 4000 respectively, matching the existing token column conventions).

`ClientSecretProtected` is encrypted via the **same** `IDataProtector` instance/purpose (`MSG.BlazorApp.LinkedIn.Tokens`) already used for member OAuth tokens in `LinkedInConnectionService` — no new Data Protection purpose is introduced.

## 4. Application & Infrastructure Layer

### New interface and types

```csharp
// Application/Features/LinkedIn/ILinkedInCredentialService.cs
public interface ILinkedInCredentialService
{
    Task<ServiceResult<IReadOnlyList<LinkedInCredentialDto>>> GetAllAsync(CancellationToken ct = default);
    Task<ServiceResult> SaveAsync(LinkedInConnectionType connectionType, string clientId, string? newClientSecret, CancellationToken ct = default);
    Task<ServiceResult<LinkedInCredentialSecrets>> GetSecretsAsync(LinkedInConnectionType connectionType, CancellationToken ct = default);
}

public record LinkedInCredentialSecrets(string ClientId, string ClientSecret);
```

```csharp
// Contracts/LinkedIn/LinkedInCredentialDto.cs — NEVER carries the secret value, by construction
public class LinkedInCredentialDto
{
    public string ConnectionType { get; init; } = string.Empty;
    public string ClientId { get; init; } = string.Empty;
    public bool HasClientSecret { get; init; }
}
```

`LinkedInCredentialSecrets` (carries the decrypted secret) is an **Application-layer-only** type, defined next to the interface — not in `Contracts`. Its only consumer is `LinkedInConnectionService`, which passes its values straight into `ILinkedInApiClient` calls and never logs, stores, or returns them elsewhere. This mirrors how `LinkedInConnectionCredentials` already isolates a member's decrypted access token from the Contracts DTOs the UI sees.

### `SaveAsync` semantics

- Upserts a `LinkedInCredential` row by `ConnectionType`.
- `clientId` is always required (validated in the request contract/validator, not here).
- `newClientSecret`: if null/empty **and** a row with an existing `ClientSecretProtected` already exists, the existing encrypted secret is left untouched (only `ClientId` updates). If null/empty and no row exists yet (first-time setup for that type), `SaveAsync` fails validation — a secret must be provided the first time.
- On decrypt failure elsewhere (`GetSecretsAsync`, e.g. after a Data Protection key-ring rotation), the credential is treated as **not configured** (logged as a warning) rather than throwing, matching the fix already applied to the Parameters feature after a real production incident there.

### `ILinkedInApiClient` — credentials become parameters, not static config

```csharp
string BuildAuthorizeUrl(string clientId, string scope, string redirectUri, string state);
Task<LinkedInTokenResult> ExchangeCodeAsync(string clientId, string clientSecret, string code, string redirectUri, CancellationToken ct = default);
Task<LinkedInTokenResult> RefreshTokenAsync(string clientId, string clientSecret, string refreshToken, CancellationToken ct = default);
```

All other `ILinkedInApiClient` methods (`GetUserInfoAsync`, `InitializeImageUploadAsync`, `UploadImageBinaryAsync`, `CreatePostAsync`, `DeletePostAsync`) are unaffected — they only need the member's bearer access token, never the app's Client ID/Secret.

`LinkedInSettings` (Infrastructure) shrinks to just `RedirectUri` and `ApiVersion`. `ClientId`/`ClientSecret` are removed from `appsettings.json` and any User Secrets entries — full cutover, no fallback, matching how the Email feature's own migration to Parameters-based storage fully removed the old `Email:Provider`/`Smtp:*`/`SendGrid:*` config sections.

### `LinkedInConnectionService` changes

- `BuildAuthorizeUrl(LinkedInConnectionType, int?)` → **becomes async**, returns `Task<ServiceResult<string>>` (previously a synchronous `string`). It now looks up that type's credentials via `ILinkedInCredentialService.GetSecretsAsync` first; if none are configured, returns `ServiceResult<string>.Fail(...)` with a message telling the admin to configure a Client ID and Secret for that type first — instead of building a URL with an empty/garbage Client ID.
- `HandleCallbackAsync` — after unprotecting `state` to recover the connection type, looks up that type's credentials before calling `_apiClient.ExchangeCodeAsync`; fails cleanly (not an exception) if not configured.
- `RefreshExpiringConnectionsAsync` — for each expiring connection, looks up its type's credentials before calling `_apiClient.RefreshTokenAsync`; deactivates the connection (existing behavior) if credentials are missing, same as any other refresh failure.

### Web layer

`/linkedin/connect/{type}` (`LinkedInEndpointExtensions.cs`) now awaits the async `BuildAuthorizeUrlAsync` and redirects to `/admin/linkedin/connections?error=1` on failure (no credentials configured) instead of assuming success.

## 5. UI — Connections Page

Each card (Personal, Organization) gains an **"App Credentials"** section above its existing status/Connect area:

- **Client ID** — plain `MudTextField`, always shows the current value (not secret; LinkedIn's Client ID is visible in the OAuth authorize URL's query string regardless).
- **Client Secret** — `MudTextField` with `InputType.Password`, **never pre-filled**. Placeholder text reads "●●●● (already set)" when `HasClientSecret` is true, "Not set" otherwise. The real value is never sent from server to browser — only the `HasClientSecret` boolean is. Leaving the field blank on save means "keep the existing secret unchanged"; typing a value overwrites it. After a successful save, the field is cleared back to empty (it never retains what was just typed).
- **Save Credentials** button, gated by `Permission:LinkedIn.Edit` (an existing, currently-unused action for the `LinkedIn` feature — no clash with `Permission:LinkedIn.Add`/`.Delete` already used for Connect/Disconnect).
- **Connect** is disabled until that card has a non-empty Client ID **and** `HasClientSecret == true` — an OAuth flow cannot start without an app registered.

Validation: Client ID is always required to save. Client Secret is required only the first time a connection type has no existing secret; otherwise blank is valid.

## 6. Migration & Testing

One new migration adding the `LinkedInCredentials` table (`ConnectionType` unique index, `ClientId`, `ClientSecretProtected`).

- `LinkedInCredentialServiceTests` — save creates/updates the row with the secret encrypted; blank secret on an existing row keeps the prior encrypted value unchanged; blank secret on a brand-new type is rejected; `GetAllAsync` never exposes anything beyond `HasClientSecret`; `GetSecretsAsync` degrades to "not configured" on a `CryptographicException` rather than throwing.
- `LinkedInApiClientTests` — updated to assert `clientId`/`clientSecret` are correctly included in the authorize URL and the token-exchange/refresh request bodies.
- `LinkedInConnectionServiceTests` — new failure-path coverage: `BuildAuthorizeUrl`, `HandleCallbackAsync`, and `RefreshExpiringConnectionsAsync` all fail cleanly (no exception) when no credentials are configured for a given connection type.

## 7. Out of Scope

- Per-user credentials (this remains a single shared, app-wide credential set per connection type, consistent with the rest of the LinkedIn feature's "shared connection" design).
- Automatic migration of the current `appsettings.json`/User Secrets `LinkedIn:ClientId`/`ClientSecret` values into the new table — the admin re-enters them once through the new UI after this ships.
- Client Secret rotation reminders/expiry tracking (LinkedIn Client Secrets don't expire on a fixed schedule the way member OAuth tokens do).
- Any change to how member OAuth tokens (`LinkedInConnection.AccessTokenProtected`/`RefreshTokenProtected`) are stored or encrypted — unaffected by this change.
