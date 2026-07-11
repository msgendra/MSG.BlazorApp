# System Parameters (Email Settings) — Design Spec

**Date:** 2026-07-11
**Status:** Approved
**Scope:** New `Parameter` entity + `/admin/parameters` admin page storing Email Settings (From address/name, SMTP, SendGrid). Encrypted-at-rest secrets, 30-day cache with edit-triggered invalidation. Rewires the existing email providers to read live, DB-backed settings instead of `appsettings.json`, and makes SMTP/SendGrid provider selection automatic based on whether a SendGrid API key is configured.

---

## 1. Architecture & Layer Placement

Follows the existing `Domain ← Contracts ← Application ← Infrastructure ← Web` rule.

| Layer | Responsibility |
|---|---|
| `Domain/Entities` | `Parameter` (generic group/JSON row) |
| `Application/Interfaces` | `IParameterService` |
| `Application/Models/Parameters` | `EmailSettingsDto`, `SmtpSettingsDto`, `SendGridSettingsDto` |
| `Application/Validators` | `EmailSettingsDtoValidator` |
| `Infrastructure/Services` | `ParameterService` (EF + HybridCache + Data Protection) |
| `Infrastructure/Email` | `EmailProviderRouter` (new, only class registered as `IEmailProvider`), `SmtpEmailProvider`, `SendGridEmailProvider` (both revised to take `EmailSettingsDto` as a parameter instead of `IOptions<T>`) |
| `Infrastructure/Settings` | `EmailSettings` (shrinks to `TemplatesPath` + `AppBaseUrl`); `SmtpSettings.cs` and `SendGridSettings.cs` are **removed** |
| `Web/Components/Pages/Admin/Parameters` | `Parameters.razor` + `Parameters.razor.cs` |

`EmailSendJob` and `IEmailJobService`/`EmailJobService` (Hangfire wiring) are **unaffected** — they only depend on `IEmailProvider`, which still resolves to a single implementation (now `EmailProviderRouter`).

No EF/HybridCache/Data-Protection references outside `Infrastructure`.

---

## 2. Data Model

Generic, group-per-row entity — not a per-feature table. Future parameter groups (beyond Email Settings) reuse this table; no new migration needed per group.

```csharp
// Domain/Entities/Parameter.cs
public class Parameter : AuditableEntity
{
    public int Id { get; set; }
    public string GroupKey { get; set; } = string.Empty;  // unique, e.g. "EmailSettings"
    public string JsonValue { get; set; } = string.Empty;  // jsonb
}
```

EF configuration (`AppDbContext.OnModelCreating`):
```csharp
builder.Entity<Parameter>(e =>
{
    e.ToTable("Parameters");
    e.Property(p => p.GroupKey).HasMaxLength(100).IsRequired();
    e.Property(p => p.JsonValue).HasColumnType("jsonb").IsRequired();
    e.HasIndex(p => p.GroupKey).IsUnique();
});
```

No soft delete — rows are only ever upserted, never removed. `GetEmailSettingsAsync` returns a default-empty `EmailSettingsDto` if the `"EmailSettings"` row doesn't exist yet (no seed data required); `UpdateEmailSettingsAsync` creates the row on first save.

### DTOs (`Application/Models/Parameters/EmailSettingsDto.cs`)

```csharp
public class EmailSettingsDto
{
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;
    public SmtpSettingsDto Smtp { get; set; } = new();
    public SendGridSettingsDto SendGrid { get; set; } = new();
}

public class SmtpSettingsDto
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;   // plaintext in memory; encrypted at rest
}

public class SendGridSettingsDto
{
    public string ApiKey { get; set; } = string.Empty;     // plaintext in memory; encrypted at rest
}
```

`System.Text.Json` serializes `EmailSettingsDto` to/from `Parameter.JsonValue`.

---

## 3. Encryption

Uses the project's existing ASP.NET Core Data Protection convention (already used elsewhere per `data-privacy.md`) — no new crypto scheme.

`ParameterService` injects `IDataProtectionProvider`, creates one protector: `provider.CreateProtector("MSG.BlazorApp.Parameters.EmailSettings")`.

- **Save path:** `Smtp.Password` and `SendGrid.ApiKey` are `Protect()`-ed in-memory on a clone of the DTO *before* `JsonSerializer.Serialize`. All other fields stay plaintext in the JSON.
- **Read path:** after `JsonSerializer.Deserialize`, those two fields are `Unprotect()`-ed before the DTO is returned to any caller.
- Empty strings are never passed through Protect/Unprotect (skip if `string.IsNullOrEmpty`) — avoids encrypting "nothing" and avoids `CryptographicException` on decrypt of an empty value.

---

## 4. Caching

Uses `Microsoft.Extensions.Caching.Hybrid` (`HybridCache`) — the current .NET recommendation over raw `IMemoryCache`, confirmed via Context7 (`/dotnet/aspnetcore.docs`). Gives stampede protection and tag-based invalidation, which directly satisfies "clear cache when someone edits."

New package reference: `Microsoft.Extensions.Caching.Hybrid` in `MSG.BlazorApp.Infrastructure.csproj`.

Registration (`InfrastructureServiceExtensions`):
```csharp
services.AddHybridCache(options =>
{
    options.DefaultEntryOptions = new HybridCacheEntryOptions
    {
        Expiration = TimeSpan.FromDays(30),
        LocalCacheExpiration = TimeSpan.FromDays(30)
    };
});
```
No distributed backing (Redis) is configured — in-process L1 cache only. Sufficient for a single-instance deployment; revisit if the app is ever scaled out to multiple instances.

`ParameterService.GetEmailSettingsAsync`:
```csharp
await _cache.GetOrCreateAsync(
    "parameters:EmailSettings",
    async ct => await LoadAndDecryptFromDbAsync(ct),
    tags: ["parameters", "parameters:EmailSettings"],
    cancellationToken: ct);
```

`ParameterService.UpdateEmailSettingsAsync` persists to the DB, then:
```csharp
await _cache.RemoveByTagAsync("parameters:EmailSettings", ct);
```
The shared `"parameters"` tag exists so a future "invalidate all parameter groups" action is a one-line `RemoveByTagAsync("parameters")`, without requiring every group's specific tag.

---

## 5. `IParameterService`

```csharp
// Application/Interfaces/IParameterService.cs
public interface IParameterService
{
    Task<ServiceResult<EmailSettingsDto>> GetEmailSettingsAsync(CancellationToken ct = default);
    Task<ServiceResult> UpdateEmailSettingsAsync(EmailSettingsDto dto, CancellationToken ct = default);
}
```

`ParameterService` (Infrastructure) follows the standard `IDbContextFactory`-per-call pattern used everywhere else in the codebase — no cross-request tracked `DbContext`.

```csharp
public async Task<ServiceResult<EmailSettingsDto>> GetEmailSettingsAsync(CancellationToken ct = default)
{
    try
    {
        var dto = await _cache.GetOrCreateAsync(
            "parameters:EmailSettings",
            async token => await LoadAndDecryptAsync(token),
            tags: ["parameters", "parameters:EmailSettings"],
            cancellationToken: ct);
        return ServiceResult<EmailSettingsDto>.Ok(dto);
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex) { return ServiceResult<EmailSettingsDto>.Fail(ex.Message); }
}
```

`UpdateEmailSettingsAsync` upserts by `GroupKey == "EmailSettings"` (find-or-create), encrypts the two secret fields, serializes, saves, then invalidates the cache tag.

---

## 6. Email Provider Wiring

Provider selection is **fully dynamic**, re-evaluated on every send: SendGrid if `SendGrid.ApiKey` is non-empty, otherwise SMTP. This removes the need for the old `Email:Provider` config switch entirely.

```csharp
// Application/Interfaces/IEmailProvider.cs — unchanged signature
public interface IEmailProvider
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
}
```

```csharp
// Infrastructure/Email/EmailProviderRouter.cs — the only class registered as IEmailProvider
public class EmailProviderRouter(
    IParameterService parameterService,
    SmtpEmailProvider smtpProvider,
    SendGridEmailProvider sendGridProvider) : IEmailProvider
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var result = await parameterService.GetEmailSettingsAsync(ct);
        var settings = result.Success ? result.Data! : new EmailSettingsDto();

        if (!string.IsNullOrWhiteSpace(settings.SendGrid.ApiKey))
            await sendGridProvider.SendAsync(settings, to, subject, htmlBody, ct);
        else
            await smtpProvider.SendAsync(settings, to, subject, htmlBody, ct);
    }
}
```

`SmtpEmailProvider` and `SendGridEmailProvider` become plain classes (registered as themselves, not as `IEmailProvider`), each taking the already-loaded `EmailSettingsDto` as a parameter — avoids a second cache lookup per send:

```csharp
public class SmtpEmailProvider
{
    public async Task SendAsync(EmailSettingsDto settings, string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        // unchanged internals — builds MimeMessage from settings.FromName/FromAddress,
        // connects with settings.Smtp.Host/Port/UseSsl, fresh SmtpClient per send (unchanged pattern)
    }
}
```

```csharp
public class SendGridEmailProvider(IHttpClientFactory httpClientFactory, ILogger<SendGridEmailProvider> logger)
{
    public async Task SendAsync(EmailSettingsDto settings, string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var httpClient = httpClientFactory.CreateClient("SendGrid");
        var client = new SendGridClient(httpClient, settings.SendGrid.ApiKey);
        // ... build SendGridMessage from settings.FromAddress/FromName as before, same >=400 status check
    }
}
```

**Why `IHttpClientFactory`:** confirmed via Context7 (`/sendgrid/sendgrid-csharp`) that `SendGridClient` has a constructor overload accepting an external `HttpClient` specifically for reuse. Building a fresh `SendGridClient` object per send is cheap (thin wrapper), but letting it create its own internal `HttpClient` (the parameterless-`HttpClient` path) per send would risk socket exhaustion under load — the classic `new HttpClient()`-per-request antipattern (confirmed via `/dotnet/aspnetcore.docs`). The factory-backed `HttpClient` is reused across sends; only the API key varies.

`services.AddHttpClient()` is added to `InfrastructureServiceExtensions` — not currently registered anywhere in the project.

### DI Registration (`InfrastructureServiceExtensions`)

```csharp
services.Configure<EmailSettings>(configuration.GetSection("Email")); // TemplatesPath, AppBaseUrl only now

services.AddHttpClient();
services.AddHybridCache(options => { /* see §4 */ });

services.AddScoped<IParameterService, ParameterService>();
services.AddScoped<SmtpEmailProvider>();
services.AddScoped<SendGridEmailProvider>();
services.AddScoped<IEmailProvider, EmailProviderRouter>();
```

`services.Configure<SmtpSettings>(...)` and `services.Configure<SendGridSettings>(...)` are removed. The `emailProvider` config-switch `if` block that previously chose between `SmtpEmailProvider`/`SendGridEmailProvider` at startup, and the singleton `ISendGridClient` registration with a baked-in API key, are both removed.

`EmailSendJob`, `IEmailJobService`, `EmailJobService`, and the Hangfire enqueue/retry mechanics are **unchanged** — they depend only on `IEmailProvider`.

---

## 7. Admin UI

Single settings-form page (not a list+dialog CRUD page — there's one settings group, one form):

- Route: `/admin/parameters`, `@attribute [Authorize(Roles = "Admin")]`
- `Web/Components/Pages/Admin/Parameters/Parameters.razor` + `Parameters.razor.cs`
- Layout: stacked `MudCard`s — "From" (FromAddress, FromName), "SMTP" (Host, Port, UseSsl switch, Username, Password), "SendGrid" (ApiKey). Both SMTP and SendGrid cards are always visible and editable; which one is actually used is determined automatically at send time (§6), not by a toggle in the UI.
- Password/ApiKey fields: `MudTextField` with `InputType.Password` + visibility-toggle adornment (existing MudBlazor convention in the codebase), pre-filled with the decrypted value on load.
- Form pattern: `OnSubmit` + `<FluentValidationValidator @ref="_v" />` + `if (!await _v.ValidateAsync()) return;` per the project's standard form convention.
- `EmailSettingsDtoValidator` (FluentValidation): `FromAddress` valid email format when provided; `Smtp.Port` in 1–65535; `Smtp.Host` required only if any other SMTP field is filled in; `SendGrid.ApiKey` has no format constraint (opaque token). Conditional rules so an admin can leave an entire section blank without validation errors.
- Save calls `IParameterService.UpdateEmailSettingsAsync(dto)`; success/failure surfaced via the existing `NotificationService`/snackbar convention.
- New nav entry "Parameters" under the Admin section (`NavMenu`).
- New resx keys: `Parameters.*` (labels/section titles), `Msg.ParametersSaved`/`Msg.ParametersSaveFailed` (notifications) — added to both `es` and `en-US` `.resx` files per the shared-resource convention.

---

## 8. Error Handling

| Level | Policy |
|---|---|
| `ParameterService` methods | Standard `ServiceResult`/`ServiceResult<T>` pattern; rethrow `OperationCanceledException`; never throw to UI |
| Missing `"EmailSettings"` row on read | Not an error — returns a default-empty `EmailSettingsDto` |
| `EmailProviderRouter` | If `GetEmailSettingsAsync` fails, falls back to a default-empty `EmailSettingsDto` (routes to SMTP with empty settings, which will fail fast in `SmtpEmailProvider` and surface via Hangfire retry/Failed queue — consistent with existing email error handling, no swallowed exceptions) |
| Data Protection Protect/Unprotect | Not caught locally — a `CryptographicException` (e.g. corrupted ciphertext) propagates up through `ServiceResult.Fail` from `GetEmailSettingsAsync`/`UpdateEmailSettingsAsync` |

---

## 9. Testing

| Subject | Approach |
|---|---|
| `ParameterServiceTests` | `TestDbContextFactory` + real `HybridCache` (via `AddHybridCache()` in the test `ServiceCollection`, in-process only) + real `IDataProtectionProvider` (`AddDataProtection()` in test DI, ephemeral key ring is fine for unit tests). Covers: default-empty DTO on first read; upsert-creates row on first save; round-trip encryption (raw `JsonValue` string does not contain plaintext secret; deserialized+decrypted DTO matches input); cache-hit avoids a second DB read (mutate DB directly between calls, assert stale cached value still returned); update invalidates cache (assert next read reflects new value) |
| `EmailProviderRouterTests` | Mock `IParameterService`; assert SendGrid path chosen when `ApiKey` non-empty, SMTP path chosen when empty or when `GetEmailSettingsAsync` fails |
| `SendGridEmailProviderTests` | Fake `IHttpClientFactory` returning an `HttpClient` wired to a stub `HttpMessageHandler`; assert request built with current API key; existing ≥400-status-throws test carried over |
| `SmtpEmailProviderTests` | Existing tests updated to pass `EmailSettingsDto` directly instead of `IOptions<EmailSettings>`/`IOptions<SmtpSettings>` |
| `EmailSettingsDtoValidatorTests` | Conditional SMTP/SendGrid section rules, port range, email format |

Build: `dotnet build MSG.BlazorApp.slnx`. Tests: `dotnet test MSG.BlazorApp.slnx`. Both reported before the task is considered done.

---

## 10. NuGet Packages

| Package | Project | Purpose |
|---|---|---|
| `Microsoft.Extensions.Caching.Hybrid` | `Infrastructure` | `HybridCache` — 30-day cache with tag-based invalidation |

No new package needed for `IHttpClientFactory` (`Microsoft.Extensions.Http` is part of the shared framework / already implicitly available via ASP.NET Core in `Web`; explicit `AddHttpClient()` call is all that's needed in `Infrastructure`).

---

## 11. Migration

New EF Core migration: `dotnet ef migrations add AddParameters --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web` — adds the `Parameters` table only. No data migration needed (no existing rows; email config continues to work from `appsettings.json`/User Secrets until an admin saves the Parameters page for the first time — at which point `SendGrid.ApiKey`/`Smtp.Password` in `appsettings.json`/User Secrets become dead config for email purposes and should be cleared by the admin, though they are not automatically deleted from `appsettings.json` by this change).

---

## 12. Out of Scope

- Generic key-value parameter editor UI (structure supports future groups via new DTOs/tabs, but no dynamic schema/admin-defined parameters)
- Multi-instance distributed cache backing (Redis) for `HybridCache` — in-process only for now
- Migrating existing `appsettings.json` Email/Smtp/SendGrid values into the new `Parameters` row automatically — first save from the admin page is what populates it
- Audit history of parameter changes beyond the standard `CreatedAt/UpdatedAt/UpdatedBy` audit fields (no per-field diff log)
- Parameter groups other than `EmailSettings`
