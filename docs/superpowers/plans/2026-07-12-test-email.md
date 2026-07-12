# Send Test Email Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a "Send Test Email" button to the `/admin/parameters` page that opens a modal, takes a destination address, and enqueues the existing generic email job using currently-saved Email Settings.

**Architecture:** Reuses the entire existing email pipeline (`IEmailJobService.EnqueueGenericEmail` → Hangfire → `EmailSendJob` → `EmailProviderRouter` → live DB-backed settings) end to end. Only new pieces: a one-field validated request DTO, a small `MudDialog` component, and a button + handler on the existing Parameters page.

**Tech Stack:** .NET 10, MudBlazor, FluentValidation, existing Hangfire-backed email job service.

## Global Constraints

- Clean Architecture layering: `Domain ← Contracts ← Application ← Infrastructure ← Web`. Never reference an outer layer from an inner one.
- Code-behind pattern: `.razor` has directives/markup only, `.razor.cs` is a partial class with `[Inject]`/`[CascadingParameter]` properties, fields, handlers. No `@code` blocks.
- All user-facing strings via `IStringLocalizer<SharedResource>`; resx keys added to BOTH `SharedResource.resx` (es, default) and `SharedResource.en-US.resx`.
- The test email uses whatever Email Settings are **currently saved** in the database — not the values currently typed into the Parameters form. No dirty-form warning.
- Subject/title/body of the test email are fixed, localized strings — not user-editable.
- After this feature is complete: `dotnet build MSG.BlazorApp.slnx` and `dotnet test MSG.BlazorApp.slnx` must both be run and their results reported.
- Branch: `feature/parameters` (already checked out — this is additive work on the same unmerged branch). Never commit to `master`.
- Design spec: `docs/superpowers/specs/2026-07-12-test-email-design.md`.

---

### Task 1: `SendTestEmailRequest` contract + validator + tests

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/Parameters/SendTestEmailRequest.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/SendTestEmailRequestValidator.cs`
- Test: `tests/MSG.BlazorApp.Tests/Validators/SendTestEmailRequestValidatorTests.cs`

**Interfaces:**
- Produces: `SendTestEmailRequest` (property `To`), `SendTestEmailRequestValidator` — consumed by `TestEmailDialog` (Task 2) via `<FluentValidationValidator />`, auto-registered by the existing `AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>()` call.

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Validators/SendTestEmailRequestValidatorTests.cs
using FluentAssertions;
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Tests.Validators;

public class SendTestEmailRequestValidatorTests
{
    private readonly SendTestEmailRequestValidator _validator = new();

    [Fact]
    public void EmptyTo_FailsValidation()
    {
        var result = _validator.TestValidate(new SendTestEmailRequest { To = "" });
        result.ShouldHaveValidationErrorFor(x => x.To);
    }

    [Fact]
    public void MalformedTo_FailsValidation()
    {
        var result = _validator.TestValidate(new SendTestEmailRequest { To = "not-an-email" });
        result.ShouldHaveValidationErrorFor(x => x.To);
    }

    [Fact]
    public void ValidTo_PassesValidation()
    {
        var result = _validator.TestValidate(new SendTestEmailRequest { To = "admin@test.com" });
        result.ShouldNotHaveValidationErrorFor(x => x.To);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~SendTestEmailRequestValidatorTests`
Expected: FAIL to compile — `SendTestEmailRequest`/`SendTestEmailRequestValidator` don't exist yet.

- [ ] **Step 3: Create the contract**

```csharp
// src/MSG.BlazorApp.Contracts/Parameters/SendTestEmailRequest.cs
using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Parameters;

public class SendTestEmailRequest
{
    [Display(Name = "Parameters.TestEmailRecipient")]
    public string To { get; set; } = string.Empty;
}
```

- [ ] **Step 4: Create the validator**

```csharp
// src/MSG.BlazorApp.Application/Validators/SendTestEmailRequestValidator.cs
using FluentValidation;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Application.Validators;

public class SendTestEmailRequestValidator : AbstractValidator<SendTestEmailRequest>
{
    public SendTestEmailRequestValidator()
    {
        RuleFor(x => x.To).NotEmpty().EmailAddress();
    }
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~SendTestEmailRequestValidatorTests`
Expected: PASS — 3 tests passed.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Parameters/SendTestEmailRequest.cs src/MSG.BlazorApp.Application/Validators/SendTestEmailRequestValidator.cs tests/MSG.BlazorApp.Tests/Validators/SendTestEmailRequestValidatorTests.cs
git commit -m "feat: add SendTestEmailRequest contract and validator"
```

---

### Task 2: `TestEmailDialog` component + resx keys

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/TestEmailDialog.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/TestEmailDialog.razor.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Consumes: `SendTestEmailRequest`/`SendTestEmailRequestValidator` (Task 1); `IEmailJobService.EnqueueGenericEmail(string to, string subject, string title, string body, string culture)` (already exists, unchanged — `src/MSG.BlazorApp.Application/Interfaces/IEmailJobService.cs`); `INotificationService` (already exists, used throughout this codebase).
- Produces: `TestEmailDialog` component — consumed by `Parameters.razor.cs` in Task 3 via `DialogService.ShowAsync<TestEmailDialog>(...)`.

- [ ] **Step 1: Add resx keys to `SharedResource.resx` (es, default)**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, insert immediately before the closing `</root>` tag (currently the last entry is `Msg.ParametersLoadFailed` at line 1295):

```xml
  <data name="Parameters.SendTestEmailButton" xml:space="preserve">
    <value>Enviar correo de prueba</value>
  </data>
  <data name="Parameters.TestEmailDialogTitle" xml:space="preserve">
    <value>Enviar correo de prueba</value>
  </data>
  <data name="Parameters.TestEmailRecipient" xml:space="preserve">
    <value>Destinatario</value>
  </data>
  <data name="Parameters.TestEmailSubject" xml:space="preserve">
    <value>Correo de prueba</value>
  </data>
  <data name="Parameters.TestEmailTitle" xml:space="preserve">
    <value>Prueba de configuración de correo</value>
  </data>
  <data name="Parameters.TestEmailBody" xml:space="preserve">
    <value>Este es un correo de prueba para verificar la configuración de correo de MSG Admin.</value>
  </data>
  <data name="Msg.TestEmailQueued" xml:space="preserve">
    <value>Correo de prueba encolado correctamente.</value>
  </data>
  <data name="Msg.TestEmailQueueFailed" xml:space="preserve">
    <value>No se pudo encolar el correo de prueba.</value>
  </data>
```

- [ ] **Step 2: Add the same keys to `SharedResource.en-US.resx`**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, insert immediately before the closing `</root>` tag:

```xml
  <data name="Parameters.SendTestEmailButton" xml:space="preserve">
    <value>Send Test Email</value>
  </data>
  <data name="Parameters.TestEmailDialogTitle" xml:space="preserve">
    <value>Send Test Email</value>
  </data>
  <data name="Parameters.TestEmailRecipient" xml:space="preserve">
    <value>Recipient</value>
  </data>
  <data name="Parameters.TestEmailSubject" xml:space="preserve">
    <value>Test Email</value>
  </data>
  <data name="Parameters.TestEmailTitle" xml:space="preserve">
    <value>Email Configuration Test</value>
  </data>
  <data name="Parameters.TestEmailBody" xml:space="preserve">
    <value>This is a test email to verify the MSG Admin email configuration.</value>
  </data>
  <data name="Msg.TestEmailQueued" xml:space="preserve">
    <value>Test email queued successfully.</value>
  </data>
  <data name="Msg.TestEmailQueueFailed" xml:space="preserve">
    <value>Failed to queue the test email.</value>
  </data>
```

- [ ] **Step 3: Create the dialog markup**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/TestEmailDialog.razor *@
<MudDialog>
    <TitleContent>@L["Parameters.TestEmailDialogTitle"]</TitleContent>
    <DialogContent>
        <EditForm Model="_model" OnValidSubmit="HandleSend">
            <FluentValidationValidator />
            <MudGrid>
                <MudItem xs="12">
                    <MudTextField @bind-Value="_model.To" Label="@L["Parameters.TestEmailRecipient"]"
                                  Variant="Variant.Outlined" For="@(() => _model.To)" />
                </MudItem>
            </MudGrid>
            <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                       Color="Color.Primary" Class="mt-3" Disabled="_sending">
                @(_sending ? L["Common.Saving"] : L["Parameters.SendTestEmailButton"])
            </MudButton>
        </EditForm>
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">@L["Common.Cancel"]</MudButton>
    </DialogActions>
</MudDialog>
```

- [ ] **Step 4: Create the dialog code-behind**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/TestEmailDialog.razor.cs
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Parameters;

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

- [ ] **Step 5: Build to verify no compile errors**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeded, 0 errors.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/TestEmailDialog.razor src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/TestEmailDialog.razor.cs src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add TestEmailDialog component"
```

---

### Task 3: Wire the button into Parameters.razor + final verification

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor.cs`

**Interfaces:**
- Consumes: `TestEmailDialog` (Task 2), `IDialogService` (MudBlazor built-in, already used throughout this codebase — see `Roles.razor.cs`/`ItemCategoryList.razor.cs` for the exact `DialogService.ShowAsync<T>(title)` call shape).

- [ ] **Step 1: Add the button to the page**

In `src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor`, replace:

```razor
        <MudButton ButtonType="ButtonType.Submit"
                   Variant="Variant.Filled" Color="Color.Primary"
                   Disabled="_saving">
            @(_saving ? L["Common.Saving"] : L["Common.SaveChanges"])
        </MudButton>
    </EditForm>
```

with:

```razor
        <MudButton ButtonType="ButtonType.Submit"
                   Variant="Variant.Filled" Color="Color.Primary"
                   Disabled="_saving">
            @(_saving ? L["Common.Saving"] : L["Common.SaveChanges"])
        </MudButton>
    </EditForm>

    <MudButton Variant="Variant.Outlined" Color="Color.Primary" Class="ml-2"
               OnClick="OpenTestEmailDialog">
        @L["Parameters.SendTestEmailButton"]
    </MudButton>
```

(The new button sits outside the `EditForm` — it doesn't submit or validate the settings form, it only opens the test-email dialog.)

- [ ] **Step 2: Add the handler to the code-behind**

In `src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor.cs`, add the `MudBlazor` using and the `IDialogService` injection alongside the existing `[Inject]` properties, and add the handler method:

```csharp
using MudBlazor;
```

```csharp
    [Inject] private IDialogService DialogService { get; set; } = default!;
```

```csharp
    private async Task OpenTestEmailDialog()
    {
        await DialogService.ShowAsync<TestEmailDialog>(L["Parameters.TestEmailDialogTitle"]);
    }
```

The full updated file should read:

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Parameters;

public partial class Parameters
{
    [Inject] private IParameterService ParameterService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;

    private readonly EmailSettingsDto _model = new();
    private bool _loaded;
    private bool _loadError;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        var result = await ParameterService.GetEmailSettingsAsync();
        if (!result.Success || result.Data is null)
        {
            _loadError = true;
            return;
        }

        _model.FromAddress = result.Data.FromAddress;
        _model.FromName = result.Data.FromName;
        _model.Smtp.Host = result.Data.Smtp.Host;
        _model.Smtp.Port = result.Data.Smtp.Port;
        _model.Smtp.UseSsl = result.Data.Smtp.UseSsl;
        _model.Smtp.Username = result.Data.Smtp.Username;
        _model.Smtp.Password = result.Data.Smtp.Password;
        _model.SendGrid.ApiKey = result.Data.SendGrid.ApiKey;

        _loaded = true;
    }

    private async Task HandleSave()
    {
        _saving = true;
        try
        {
            var result = await ParameterService.UpdateEmailSettingsAsync(_model);
            if (result.Success)
                Notification.ShowSuccess(L["Msg.ParametersSaved"]);
            else
                Notification.ShowErrors(result.Errors, L["Msg.ParametersSaveFailed"]);
        }
        catch (Exception)
        {
            Notification.ShowError(L["Msg.ParametersSaveFailed"]);
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task OpenTestEmailDialog()
    {
        await DialogService.ShowAsync<TestEmailDialog>(L["Parameters.TestEmailDialogTitle"]);
    }
}
```

- [ ] **Step 3: Build the full solution**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Run the full test suite**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass (295 + the 3 new validator tests = 298).

- [ ] **Step 5: Manual smoke test**

Run: `dotnet run --project src/MSG.BlazorApp.Web`
- Log in as `admin@msgapp.com` / `Admin@123456`.
- Navigate to `/admin/parameters`.
- Click "Send Test Email" — confirm the modal opens.
- Enter an invalid value (e.g. `notanemail`) and submit — confirm a validation error appears and no job is enqueued.
- Enter a valid email address and submit — confirm a success snackbar appears and the dialog closes.
- Navigate to `/jobs` (Hangfire dashboard) and confirm a `SendGenericEmailAsync` job was enqueued.
- Stop the app afterward.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor.cs
git commit -m "feat: wire Send Test Email button into Parameters page"
```

---

## Out of Scope (carried over from the design spec)

- Editable subject/body for the test email
- Testing unsaved/in-progress form values
- Any UI signal distinguishing "test email actually sent" vs. "test email queued"
