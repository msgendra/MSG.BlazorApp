# Send Test Email — Design Spec

**Date:** 2026-07-12
**Status:** Approved
**Scope:** A "Send Test Email" button on the `/admin/parameters` page that opens a modal, takes a destination address, and enqueues an existing generic email job using currently-saved Email Settings.

---

## 1. Architecture & Layer Placement

Follows the existing `Domain ← Contracts ← Application ← Infrastructure ← Web` rule. No new Infrastructure or Domain code — this reuses the existing email-sending pipeline end to end (`IEmailJobService.EnqueueGenericEmail` → Hangfire → `EmailSendJob.SendGenericEmailAsync` → `EmailProviderRouter` → live, DB-backed settings).

| Layer | Addition |
|---|---|
| `Contracts/Parameters` | `SendTestEmailRequest` — one field, `To` |
| `Application/Validators` | `SendTestEmailRequestValidator` |
| `Web/Components/Pages/Admin/Parameters` | `TestEmailDialog.razor` + `.razor.cs` (new); `Parameters.razor`/`.razor.cs` gain a button + handler |

No changes to `IEmailJobService`, `EmailSendJob`, `EmailProviderRouter`, or `IParameterService` — `EnqueueGenericEmail(string to, string subject, string title, string body, string culture)` already exists and does exactly what a test email needs.

---

## 2. Settings Source

The test email uses whatever Email Settings are **currently saved** in the database — the same live settings any real email uses (via `EmailProviderRouter`/`IParameterService`), not the values currently typed into the form. If nothing has been saved yet (or saved values are wrong), the send will fail the same way any misconfigured email fails today — via Hangfire retry into the Failed queue, visible at `/jobs`. No dirty-form warning, no unsaved-changes guard — the button always tests the saved state, and admins are expected to save before testing new credentials.

---

## 3. Contracts & Validation

```csharp
// Contracts/Parameters/SendTestEmailRequest.cs
public class SendTestEmailRequest
{
    [Display(Name = "Parameters.TestEmailRecipient")]
    public string To { get; set; } = string.Empty;
}
```

```csharp
// Application/Validators/SendTestEmailRequestValidator.cs
public class SendTestEmailRequestValidator : AbstractValidator<SendTestEmailRequest>
{
    public SendTestEmailRequestValidator()
    {
        RuleFor(x => x.To).NotEmpty().EmailAddress();
    }
}
```

Mirrors `ForgotPasswordRequestValidator` — the simplest existing one-field email validator in this codebase.

---

## 4. Dialog

`TestEmailDialog.razor` follows the same shape as `RoleCreateDialog.razor` (the simplest existing dialog in this codebase): `MudDialog` → `EditForm` + `FluentValidationValidator` → one `MudTextField` bound to `SendTestEmailRequest.To` → Send button in `DialogContent`, Cancel in `DialogActions`.

```csharp
// TestEmailDialog.razor.cs
public partial class TestEmailDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Inject] private IEmailJobService EmailJobService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly SendTestEmailRequest _model = new();
    private bool _sending;

    private void HandleSend()
    {
        _sending = true;
        try
        {
            EmailJobService.EnqueueGenericEmail(
                _model.To,
                L["Parameters.TestEmailSubject"],
                L["Parameters.TestEmailTitle"],
                L["Parameters.TestEmailBody"],
                CultureInfo.CurrentUICulture.Name);

            Notification.ShowSuccess(L["Msg.TestEmailQueued"]);
            MudDialog.Close(DialogResult.Ok(true));
        }
        catch (Exception)
        {
            Notification.ShowError(L["Msg.TestEmailQueueFailed"]);
        }
        finally
        {
            _sending = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
```

`EnqueueGenericEmail` is synchronous (`void`, delegates straight to `IBackgroundJobService.Enqueue`) — no `await`, no `Task`. The try/catch guards against the one realistic failure mode (Hangfire storage unreachable), matching the error-handling shape of every other dialog in this codebase.

Subject/title/body are fixed, localized strings — not user-editable. This is a connectivity check, not a compose-your-own-email tool.

---

## 5. Parameters Page Changes

`Parameters.razor`: add a second button next to the existing Save button (outside the `EditForm`, since it doesn't submit/validate the settings form):

```razor
<MudButton Variant="Variant.Outlined" Color="Color.Primary" Class="ml-2"
           OnClick="OpenTestEmailDialog">
    @L["Parameters.SendTestEmailButton"]
</MudButton>
```

`Parameters.razor.cs`: inject `IDialogService`, add:

```csharp
[Inject] private IDialogService DialogService { get; set; } = default!;

private async Task OpenTestEmailDialog()
{
    await DialogService.ShowAsync<TestEmailDialog>(L["Parameters.TestEmailDialogTitle"]);
}
```

No result-handling needed from the dialog — it manages its own success/failure notification internally, matching the fire-and-forget nature of every other email enqueue in this app.

---

## 6. Localization

New resx keys (both `SharedResource.resx` es-default and `SharedResource.en-US.resx`):

| Key | es | en-US |
|---|---|---|
| `Parameters.SendTestEmailButton` | Enviar correo de prueba | Send Test Email |
| `Parameters.TestEmailDialogTitle` | Enviar correo de prueba | Send Test Email |
| `Parameters.TestEmailRecipient` | Destinatario | Recipient |
| `Parameters.TestEmailSubject` | Correo de prueba | Test Email |
| `Parameters.TestEmailTitle` | Prueba de configuración de correo | Email Configuration Test |
| `Parameters.TestEmailBody` | Este es un correo de prueba para verificar la configuración de correo de MSG Admin. | This is a test email to verify the MSG Admin email configuration. |
| `Msg.TestEmailQueued` | Correo de prueba encolado correctamente. | Test email queued successfully. |
| `Msg.TestEmailQueueFailed` | No se pudo encolar el correo de prueba. | Failed to queue the test email. |

---

## 7. Testing

- `SendTestEmailRequestValidatorTests` — empty `To` fails, malformed email fails, valid email passes. Mirrors the existing validator test pattern (e.g. `EmailSettingsDtoValidatorTests`).
- No new tests for `TestEmailDialog`/`Parameters.razor` changes — thin UI wrappers over already-tested `IEmailJobService`/`EnqueueGenericEmail` (same rationale as the rest of the Parameters page: verified by a manual smoke test, not unit tests).
- Manual smoke test: click Send Test Email, enter a valid address, confirm the job appears in `/jobs` (Hangfire dashboard) and, with real SMTP/SendGrid settings configured, that the email actually arrives.

Build: `dotnet build MSG.BlazorApp.slnx`. Tests: `dotnet test MSG.BlazorApp.slnx`. Both reported before the task is considered done.

---

## 8. Out of Scope

- Editable subject/body for the test email (fixed content only)
- Testing unsaved/in-progress form values (explicitly deferred — tests only the saved DB state)
- Any UI signal distinguishing "test email actually sent" vs. "test email queued" — the dialog only confirms the enqueue succeeded, consistent with the fire-and-forget nature of the rest of the email system
