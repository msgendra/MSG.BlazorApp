# Localization Rules

## Architecture

- **Shared resource pattern**: empty marker class `SharedResource` in `MSG.BlazorApp.Contracts.Localization` — `.resx` files must be in the same namespace/folder as this class
- `AddLocalization()` with **NO** `ResourcesPath` argument — setting ResourcesPath breaks the shared-resource marker class pattern
- Supported cultures defined in `SupportedCultures.cs` (Contracts): `All = ["es", "en-US"]`, `Default = "es"`
- Default language is Spanish (`"es"`); English (`"en-US"`) is the override

## Resx Files

Location: `src/MSG.BlazorApp.Contracts/Localization/`

| File | Purpose |
|------|---------|
| `SharedResource.resx` | Spanish (default/fallback) |
| `SharedResource.en-US.resx` | English overrides |

Both are `EmbeddedResource` in `MSG.BlazorApp.Contracts.csproj`. The project sets `EnableDefaultEmbeddedResourceItems=false` and lists them explicitly.

### Key Namespaces

| Prefix | Purpose |
|--------|---------|
| `Common.*` | Shared field labels (Email, Password, FirstName, …) |
| `Auth.*` | Login, register, reset password pages |
| `Nav.*` | Navigation items (Dashboard, Users, MyProfile, Logout) |
| `Dashboard.*` | Dashboard page strings |
| `Users.*` | Users admin page, dialogs, table columns |
| `Profile.*` | User profile tabs, field labels, buttons |
| `Settings.*` | Theme, typography, notification position, language |
| `Errors.*` | Error pages (PageNotFoundTitle, PageNotFound) |
| `Msg.*` | Snackbar/notification messages (ProfileUpdated, UserCreated, …) |
| `Validation.*` | Custom FluentValidation messages only (built-ins auto-translate) |
| `AuditLog.*` | Audit log page, filters, columns, dialogs |

## Middleware & Culture Cookie

`UseRequestLocalization` in `WebEndpointExtensions.cs`:
- All default providers cleared; only `CookieRequestCultureProvider` remains
- Cookie name: `.AspNetCore.Culture`
- Cookie value format: `c%3D{culture}%7Cuic%3D{culture}` (URL-encoded `c={culture}|uic={culture}`)

JS interop object in `App.razor`:
```js
window.blazorCulture = {
    get: () => document.cookie.match(/\.AspNetCore\.Culture=([^;]+)/)?.[1] ?? null,
    set: (value) => {
        const encoded = `c%3D${value}%7Cuic%3D${value}`;
        document.cookie = `.AspNetCore.Culture=${encoded}; path=/; max-age=31536000`;
    }
};
```

## Per-User Culture (DB-Driven)

- `UserSettingsDto.CultureCode` stores the user's chosen culture (additive JSON column field, defaults to `"es"`)
- `AdminLayout.OnInitializedAsync` calls `await JS.InvokeVoidAsync("blazorCulture.set", settings.CultureCode)` after `SessionState.Initialize` — keeps cookie in sync with DB on every login
- Culture change in Settings tab: save to DB → set cookie via JS → `Navigation.NavigateTo(uri, forceLoad: true)` — **forceLoad is required** so the new HTTP request triggers middleware re-read

## Using Localizer in Blazor Components

In code-behind (`.razor.cs`):
```csharp
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

[Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
```

In markup (`.razor`):
```razor
@L["Nav.MyProfile"]
@L["Users.CountFooter", count]   // for format strings with {0}
```

The `@using` directives for `Microsoft.Extensions.Localization` and `MSG.BlazorApp.Contracts.Localization` are in `_Imports.razor` — no per-file using needed in markup.

## FluentValidation — Display Names

All request class properties that appear in validation messages need `[Display(Name = "ResourceKey")]`:
```csharp
[Display(Name = "Common.FirstName")]
public string FirstName { get; set; } = string.Empty;
```
The `Name` value is the **resource key** (not display text). `DisplayNameResolver` resolves it at runtime.

### DisplayNameResolver (Program.cs)
Registered once, after `var app = builder.Build()`:
```csharp
var localizerFactory = app.Services.GetRequiredService<IStringLocalizerFactory>();
ValidatorOptions.Global.DisplayNameResolver = (_, member, _) =>
{
    if (member == null) return null;
    var key = member.GetCustomAttribute<DisplayAttribute>()?.GetName();
    if (key == null) return null;
    var result = localizerFactory.Create(typeof(SharedResource))[key];
    return result.ResourceNotFound ? null : result.Value;
};
```

### Custom Validator Messages
Use the lambda form — never string interpolation:
```csharp
.WithMessage(x => localizer["Validation.PasswordsMustMatch"])
```
FluentValidation v12 built-in messages (NotEmpty, MinLength, EmailAddress, etc.) **auto-translate** via `CultureInfo.CurrentUICulture` — no extra work needed.

## Intentionally NOT Localized

- Language option display names (`"Español"`, `"English"`) — users must find their language regardless of current locale
- Brand name `"MSG Admin"` in `AdminLayout.razor` — product name, not translated
