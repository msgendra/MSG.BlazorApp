---
name: project-email-service
description: Email service feature — Fluid.Core Liquid templates, SMTP/SendGrid providers, Hangfire job, welcome email with reset-password token flow
metadata:
  type: project
---

Email infrastructure is fully wired. Committed in `0d75e73`. Fire-and-forget via Hangfire. Provider selected at runtime via `Email:Provider` config (`"Smtp"` or `"SendGrid"`).

**Why:** All transactional emails (welcome, password reset, 2FA) route through a single abstraction (`IEmailProvider`) driven by Liquid templates, so copy and branding changes never touch C# code.

**How to apply:** Inject `IEmailJobService` (scoped) and call the typed enqueue method. Never call `IEmailProvider` or `EmailSendJob` directly from the UI layer.

## Key Files

| File | Purpose |
|---|---|
| `src/MSG.BlazorApp.Application/Interfaces/IEmailJobService.cs` | Application-layer contract; callers only depend on this |
| `src/MSG.BlazorApp.Application/Interfaces/IEmailTemplateService.cs` | `RenderAsync(templateName, model, culture)` contract |
| `src/MSG.BlazorApp.Application/Interfaces/IEmailProvider.cs` | `SendAsync(to, subject, htmlBody, ct)` contract |
| `src/MSG.BlazorApp.Application/Models/Email/WelcomeEmailModel.cs` | `record WelcomeEmailModel(string DisplayName, string AppName, string SetPasswordUrl)` |
| `src/MSG.BlazorApp.Infrastructure/Email/FluidEmailTemplateService.cs` | Singleton; parses and renders Liquid templates with `IgnoreCasing = true` (Fluid 2.14.0) |
| `src/MSG.BlazorApp.Infrastructure/Email/SmtpEmailProvider.cs` | MailKit — creates a new `SmtpClient` per send; optional auth guard |
| `src/MSG.BlazorApp.Infrastructure/Email/SendGridEmailProvider.cs` | SendGrid SDK — checks `response.StatusCode ≥ 400`, logs body, throws |
| `src/MSG.BlazorApp.Infrastructure/Email/EmailHtmlHelper.cs` | `internal static StripHtmlTags(html)` — plain-text fallback for both providers |
| `src/MSG.BlazorApp.Infrastructure/Email/EmailSendJob.cs` | Hangfire job class; `[AutomaticRetry(Attempts = 3)]` on job methods only |
| `src/MSG.BlazorApp.Infrastructure/Email/EmailJobService.cs` | Scoped; delegates to `IBackgroundJobService.Enqueue<EmailSendJob>` |
| `src/MSG.BlazorApp.Infrastructure/Settings/EmailSettings.cs` | Root settings: `Provider`, `FromAddress`, `FromName`, `AppBaseUrl`, nested `Smtp` and `SendGrid` |
| `src/MSG.BlazorApp.Infrastructure/Templates/` | Liquid template files — `{name}.{culture}.liquid` (e.g. `welcome.es.liquid`) |

## Settings Structure

```json
// appsettings.json — placeholders only; real values via User Secrets / env vars
"Email": {
  "Provider": "SendGrid",
  "FromAddress": "noreply@example.com",
  "FromName": "MSG Admin",
  "AppBaseUrl": "https://localhost:5001",
  "Smtp": {
    "Host": "",
    "Port": 587,
    "Username": "",
    "Password": "",
    "UseSsl": true
  },
  "SendGrid": {
    "ApiKey": ""
  }
}
```

`ApiKey`, `Username`, and `Password` are **never** stored in source control — use User Secrets in dev, environment variables in prod.

## Adding a New Email Type

1. Add a Liquid template pair: `Templates/{name}.es.liquid` + `Templates/{name}.en-US.liquid`
2. Add a model record in `Application/Models/Email/`
3. Add a job method to `EmailSendJob` with `[AutomaticRetry(Attempts = 3)]`
4. Add a typed enqueue method to `IEmailJobService` and `EmailJobService`
5. Call from your service via `_emailJobService.EnqueueXxx(...)`

## Welcome Email + Reset-Password Token Flow

When an admin creates a user:
- `UserManager.CreateAsync(user)` — **no password overload** → `PasswordHash` is `null`
- `UserManager.GeneratePasswordResetTokenAsync(user)` → token
- URL built as: `{AppBaseUrl}/reset-password?email={email}&token={token}`
- `IEmailJobService.EnqueueWelcomeEmail(email, displayName, culture, setPasswordUrl)` fires the job
- Template button says "Establecer contraseña" / "Set your password" → links to the reset page
- Token is valid for 60 minutes (Identity default)
- User arrives at `/reset-password`, enters and confirms new password, then logs in normally

`ResetPasswordAsync` sets a new `PasswordHash` regardless of the previous value — passwordless creation works correctly with this flow.

## Fluid 2.14.0 Gotchas

- **No `TemplateOptions.TemplateCache`** — removed in 2.14; don't reference it
- **No `DefaultFileExtension`** — not part of the API; read files manually with `File.ReadAllText`
- **No `StringComparers.CamelCase`** — use `TemplateOptions.Default` with `MemberAccessStrategy.IgnoreCasing = true` instead:
  ```csharp
  var options = new TemplateOptions();
  options.MemberAccessStrategy.IgnoreCasing = true;
  ```
- Model properties are accessed in templates as `{{ displayName }}` (lower-camel), `{{ setPasswordUrl }}`, etc.

## SendGrid Response Check (Required)

`ISendGridClient.SendEmailAsync` returns a `Response` object — it does **not** throw on failure. Always check:

```csharp
var response = await _client.SendEmailAsync(msg, ct).ConfigureAwait(false);
if ((int)response.StatusCode >= 400)
{
    var body = await response.Body.ReadAsStringAsync(ct).ConfigureAwait(false);
    _logger.LogError("SendGrid error {StatusCode}: {Body}", (int)response.StatusCode, body);
    throw new InvalidOperationException($"SendGrid returned {(int)response.StatusCode}: {body}");
}
```

**Why:** Hangfire catches the exception and retries. Without this check, 4xx/5xx responses are silently ignored — emails are never sent and no error appears anywhere.

## SMTP Auth Guard

Some SMTP servers (MailHog, relay-only) don't accept `AUTH` commands. Guard:

```csharp
if (!string.IsNullOrEmpty(smtp.Username) && !string.IsNullOrEmpty(smtp.Password))
    await client.AuthenticateAsync(smtp.Username, smtp.Password, ct);
```

## [AutomaticRetry] Placement

`[AutomaticRetry(Attempts = N)]` belongs **only on job methods** (methods on `EmailSendJob`). Placing it on `IEmailProvider.SendAsync` has no effect — Hangfire never calls provider methods directly.

## Tests

- `tests/MSG.BlazorApp.Tests/Email/FluidEmailTemplateServiceTests.cs` — template rendering, culture fallback, missing template throws
- `tests/MSG.BlazorApp.Tests/Email/SmtpEmailProviderTests.cs` — auth guard, MailKit call
- `tests/MSG.BlazorApp.Tests/Email/SendGridEmailProviderTests.cs` — success path, 4xx throws
- `tests/MSG.BlazorApp.Tests/Email/EmailSendJobTests.cs` — welcome email enqueue, model shape
- `tests/MSG.BlazorApp.Tests/Email/EmailJobServiceTests.cs` — delegation to IBackgroundJobService
