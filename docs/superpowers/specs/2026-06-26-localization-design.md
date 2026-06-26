# Localization Design — MSG.BlazorApp

**Date:** 2026-06-26  
**Branch:** feature/localization  
**Approach:** Cookie + Middleware (Approach A — standard ASP.NET Core)

---

## 1. Goals

- Full UI translation for all labels, headings, buttons, and validation messages.
- Format localization for dates, numbers, and currencies via `CultureInfo`.
- Per-user language preference persisted in the existing `UserSettings` JSON column.
- Languages at launch: **Spanish `es` (default)** and **English `en-US`**.

---

## 2. Architecture Overview

Culture is a **request-level concern** — ASP.NET Core middleware sets `CultureInfo.CurrentCulture` and `CultureInfo.CurrentUICulture` before the Blazor circuit starts. Changing culture at runtime within the circuit is not supported; a page reload is required.

The culture source of truth is a cookie (`.AspNetCore.Culture`) written by the app — not the browser's Accept-Language header. This ensures the displayed language is always what the user explicitly chose.

**Flow:**
1. User sets language in Profile → Settings tab.
2. App saves `CultureCode` to DB (via `UserSettings` JSON) and writes the culture cookie via JS interop.
3. Page force-reloads (`forceLoad: true`).
4. `UseRequestLocalization` middleware reads the cookie, sets culture for the circuit.
5. `IStringLocalizer<SharedResource>` resolves `.resx` strings for the active culture automatically.

On every login, `AdminLayout.OnInitializedAsync` re-syncs the cookie from the user's stored settings so reconnects always use the correct culture.

---

## 3. Supported Cultures

Declared as constants in `Contracts` to avoid magic strings across layers:

```csharp
// MSG.BlazorApp.Contracts/Localization/SupportedCultures.cs
public static class SupportedCultures
{
    public static readonly string[] All = ["es", "en-US"];
    public const string Default = "es";
}
```

---

## 4. Data Model Changes

### `UserSettingsDto` (Contracts)
Add one field — additive, no migration needed:
```csharp
public string CultureCode { get; init; } = SupportedCultures.Default;
```

### `UpdateSettingsRequest` (Contracts)
```csharp
public string CultureCode { get; set; } = SupportedCultures.Default;
```

`UserSettingsSerializer` requires no changes — JSON round-trip handles the new string field automatically. Old JSON blobs without `CultureCode` deserialize to the default value `"es"`.

---

## 5. Resource Files

**Location:** `src/MSG.BlazorApp.Contracts/Localization/`

Resources live in Contracts so FluentValidation validators (Application layer, which references Contracts) and Blazor components (Web layer) can both inject `IStringLocalizer<SharedResource>` without cross-layer violations.

**Why not `ResourcesPath`:** The ASP.NET Core docs explicitly state that `ResourcesPath` cannot be combined with the shared-resource class pattern used for cross-assembly resources. Therefore `AddLocalization()` is called without `ResourcesPath`.

### Files

| File | Purpose |
|---|---|
| `SharedResource.cs` | Empty marker class — tells the runtime where to find the `.resx` files |
| `SharedResource.resx` | Spanish strings (default; Build Action: Embedded Resource) |
| `SharedResource.en-US.resx` | English strings (Build Action: Embedded Resource) |

### `Contracts.csproj` addition
```xml
<ItemGroup>
  <EmbeddedResource Include="Localization\SharedResource.resx" />
  <EmbeddedResource Include="Localization\SharedResource.en-US.resx" />
</ItemGroup>
```

### Key naming convention
Feature-prefixed, PascalCase noun phrases. Spanish in `.resx` (default), English in `.en-US.resx`.

| Key | Spanish | English |
|---|---|---|
| `Common.Save` | Guardar | Save |
| `Common.Cancel` | Cancelar | Cancel |
| `Common.Confirm` | Confirmar | Confirm |
| `Common.Delete` | Eliminar | Delete |
| `Common.Edit` | Editar | Edit |
| `Auth.LoginButton` | Ingresar | Sign In |
| `Auth.RegisterButton` | Registrarse | Register |
| `Users.Title` | Usuarios | Users |
| `Users.CreateButton` | Nuevo Usuario | New User |
| `Users.EditTitle` | Editar Usuario | Edit User |
| `Roles.Title` | Roles | Roles |
| `Profile.PersonalDataTab` | Datos Personales | Personal Data |
| `Profile.SecurityTab` | Seguridad | Security |
| `Profile.SettingsTab` | Configuración | Settings |
| `Settings.LanguageLabel` | Idioma | Language |
| `Settings.ThemeLabel` | Tema | Theme |
| `Validation.InvalidCulture` | El idioma seleccionado no es válido. | The selected language is not valid. |

> **Note:** The key table above is a **starter set only**. A full audit of all existing UI strings across every component must be done during implementation to produce the complete list. FluentValidation's built-in messages (NotNull, NotEmpty, MaximumLength, etc.) auto-translate via `CultureInfo.CurrentUICulture` — no resource keys needed for those. Only custom messages require keys.

---

## 6. Service Registration

### `WebServiceExtensions.cs` (`AddWebServices`)
```csharp
services.AddLocalization();   // No ResourcesPath — shared resource class pattern
```

### `WebEndpointExtensions.cs` (`MapWebEndpoints`, before `MapRazorComponents`)
```csharp
var locOptions = new RequestLocalizationOptions()
    .SetDefaultCulture(SupportedCultures.Default)
    .AddSupportedCultures(SupportedCultures.All)
    .AddSupportedUICultures(SupportedCultures.All);

locOptions.RequestCultureProviders.Clear();
locOptions.RequestCultureProviders.Add(new CookieRequestCultureProvider());

app.UseRequestLocalization(locOptions);
```

Providers are cleared to prevent Accept-Language header or query-string from overriding the user's explicit choice.

---

## 7. Culture Cookie

### JS interop (`blazorCulture`)
Added to `wwwroot/js/app.js` (or inline in `App.razor`):

```js
window.blazorCulture = {
    get: () => document.cookie.match(/\.AspNetCore\.Culture=([^;]+)/)?.[1] ?? null,
    set: (value) => {
        const encoded = `c%3D${value}%7Cuic%3D${value}`;
        document.cookie = `.AspNetCore.Culture=${encoded}; path=/; max-age=31536000`;
    }
};
```

The cookie value format `c%3D{culture}%7Cuic%3D{culture}` is the URL-encoded form of `c={culture}|uic={culture}` expected by `CookieRequestCultureProvider`.

### `AdminLayout.OnInitializedAsync` — cookie sync on login
```csharp
await JS.InvokeVoidAsync("blazorCulture.set", settings.CultureCode);
```

Called after `SessionState.Initialize(...)`. Ensures the cookie always reflects the DB setting, even if the user logs in from a new device.

### `UserProfile.HandleSaveSettings` — cookie write + reload on change
```csharp
// After successful save:
await JS.InvokeVoidAsync("blazorCulture.set", _settingsModel.CultureCode);
Navigation.NavigateTo(Navigation.Uri, forceLoad: true);
```

`forceLoad: true` triggers a new HTTP request so the middleware picks up the updated cookie.

---

## 8. Validator Changes

All validators in Application inject `IStringLocalizer<SharedResource>` for custom messages. Built-in FluentValidation messages need no changes.

### `UpdateSettingsRequestValidator` — new `CultureCode` rule
```csharp
RuleFor(x => x.CultureCode)
    .Must(c => SupportedCultures.All.Contains(c))
    .WithMessage(x => localizer["Validation.InvalidCulture"]);
```

### Pattern for all validators
```csharp
public class MyValidator : AbstractValidator<MyRequest>
{
    public MyValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.Name)
            .NotEmpty()             // built-in: auto-translated by FluentValidation
            .WithMessage(x => localizer["Validation.CustomKey"]);  // custom only
    }
}
```

---

## 9. Component Changes

Every Blazor component code-behind adds:
```csharp
[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
```

Markup uses `@L["Key"]`:
```razor
<MudButton>@L["Common.Save"]</MudButton>
<MudText Typo="Typo.h5">@L["Users.Title"]</MudText>
```

**Scope of components to update:** All pages under `Components/Pages/` and shared components under `Components/Shared/` and `Components/Layout/`. Dialog components inherit from their hosting page — no separate injection needed beyond what they already use.

---

## 10. `UserSessionState` — No Changes

Culture is a request-level concern, not a reactive runtime state. `UserSessionState` does not gain a `CultureCode` property. The existing `OnChange` / `ApplySettings` flow is untouched.

---

## 11. Testing

| Test class | What it covers |
|---|---|
| `UpdateSettingsRequestValidatorTests` | `CultureCode` rejects `"fr"`, `""`, `null`; accepts `"es"`, `"en-US"` |
| `UserSettingsSerializerTests` | Round-trip with `CultureCode`; old JSON without field deserializes to `"es"` |
| `SupportedCulturesTests` | `Default` is in `All`; `All` contains exactly `"es"` and `"en-US"` |

JS interop (cookie write) is not unit-testable and is excluded from test scope.

---

## 12. Out of Scope

- Right-to-left (RTL) layout support.
- Pluralization rules.
- Admin UI for managing translation keys at runtime.
- Additional languages beyond `es` and `en-US`.
- Per-tenant or per-role language overrides.
