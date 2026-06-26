# User Settings & Theming — Design Spec

**Date:** 2026-06-26  
**Status:** Approved  

## Overview

Add a **Settings** tab to the User Profile page where each user can choose a colour theme (Indigo / Teal / Rose), toggle dark mode, and pick a snackbar position. Settings are persisted as JSON on `ApplicationUser`, propagated via a custom claim, and take effect after the user's next login.

---

## 1. Data Model & Storage

### Enums (`Contracts` layer)

```csharp
// Contracts/Users/ThemePreference.cs
public enum ThemePreference { Indigo, Teal, Rose }

// Contracts/Users/SnackbarPosition.cs
public enum SnackbarPosition { TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight }
```

### DTOs (`Contracts` layer)

```csharp
// Contracts/Users/UserSettingsDto.cs
public record UserSettingsDto
{
    public ThemePreference Theme { get; init; } = ThemePreference.Indigo;
    public bool IsDarkMode { get; init; } = false;
    public SnackbarPosition SnackbarPosition { get; init; } = SnackbarPosition.TopRight;
}

// Contracts/Users/UpdateSettingsRequest.cs
public class UpdateSettingsRequest
{
    public ThemePreference Theme { get; set; } = ThemePreference.Indigo;
    public bool IsDarkMode { get; set; } = false;
    public SnackbarPosition SnackbarPosition { get; set; } = SnackbarPosition.TopRight;
}
```

### `ApplicationUser` (`Domain` layer)

Add one nullable string property to store JSON-serialized `UserSettingsDto`:

```csharp
public string? UserSettings { get; set; }
```

An EF Core migration adds the corresponding nullable `text` column to the `Users` table.

---

## 2. Claims Propagation

### New claim type (`Contracts/Common/AppClaimTypes.cs`)

```csharp
public const string UserSettings = "app:userSettings";
```

### `ApplicationUserClaimsPrincipalFactory` (`Infrastructure` layer)

Always emits the `app:userSettings` claim — even when `UserSettings` is null — so the layout always has a value:

```csharp
var settings = user.UserSettings is not null
    ? JsonSerializer.Deserialize<UserSettingsDto>(user.UserSettings) ?? new UserSettingsDto()
    : new UserSettingsDto();

identity.AddClaim(new Claim(AppClaimTypes.UserSettings, JsonSerializer.Serialize(settings)));
```

Defaults when `UserSettings` is null: `ThemePreference.Indigo`, `IsDarkMode = false`, `SnackbarPosition.TopRight`.

---

## 3. Theme Definitions

A new static class `AppThemes` in the `Web` layer (`Web/Themes/AppThemes.cs`) defines three `MudTheme` objects and a `Resolve` method.

| Theme | Primary | Secondary | Character |
|-------|---------|-----------|-----------|
| **Indigo** | `#3F51B5` | `#009688` (Teal) | Cool blue-purple + teal accent |
| **Teal** | `#00796B` | `#FFA726` (Amber) | Deep green + warm amber accent |
| **Rose** | `#AD1457` | `#7B1FA2` (Purple) | Deep pink + violet accent |

Each theme defines both `PaletteLight` and `PaletteDark` (lightened primaries for dark backgrounds). The `IsDarkMode` flag on `MudThemeProvider` controls which palette MudBlazor renders.

```csharp
public static (MudTheme Theme, bool IsDarkMode) Resolve(ThemePreference preference, bool isDarkMode) =>
    preference switch
    {
        ThemePreference.Teal => (Teal, isDarkMode),
        ThemePreference.Rose => (Rose, isDarkMode),
        _                    => (Indigo, isDarkMode),
    };
```

A companion extension method `SnackbarPositionExtensions.ToPositionClass()` in the Web layer maps `SnackbarPosition` → `Defaults.Classes.Position.*` string, keeping the layout clean.

---

## 4. AdminLayout Wiring

`AdminLayout` gets a code-behind (`AdminLayout.razor.cs`); the existing `@code` block moves there.

On `OnInitializedAsync`:
1. Read `app:userSettings` claim from `AuthenticationState`
2. Deserialize to `UserSettingsDto` (fall back to defaults if null/invalid)
3. Call `AppThemes.Resolve()` → set `_theme` and `_isDarkMode`
4. Call `Snackbar.Configuration.PositionClass = settings.SnackbarPosition.ToPositionClass()`

The `.razor` file updates the provider:

```razor
<MudThemeProvider Theme="@_theme" IsDarkMode="@_isDarkMode" />
```

`ISnackbar` is scoped per-circuit, so mutating its `Configuration` at layout init applies for the entire session.

---

## 5. Profile Settings Tab & Service

### Application layer

```csharp
// IProfileService.cs — new method
Task<ServiceResult> UpdateSettingsAsync(string userId, UpdateSettingsRequest request);
```

### Infrastructure layer

`ProfileService.UpdateSettingsAsync`:
1. Find user via `UserManager.FindByIdAsync`
2. Map `UpdateSettingsRequest` → `UserSettingsDto`
3. Serialize to JSON → assign to `user.UserSettings`
4. Call `UserManager.UpdateAsync`
5. Return `ServiceResult.Ok` / `ServiceResult.Fail`

### Web layer — Settings tab UI

New `MudTabPanel` (Text="Settings", Icon=Settings) added to `UserProfile.razor` with:

- `MudSelect<ThemePreference>` — Theme selector (Indigo / Teal / Rose)
- `MudSwitch` — Dark Mode toggle
- `MudSelect<SnackbarPosition>` — Snackbar Position selector
- `MudButton` — Save Settings
- On success: `MudAlert Severity="Info"` — "Settings saved. Changes will take effect after your next login."

No `FluentValidationValidator` needed — all inputs are enum selects; invalid values are impossible from the UI.

`UserProfile.razor.cs` loads current settings from `_profile` on `OnInitializedAsync` and pre-populates the settings model. `_profile` needs a `UserSettingsDto? Settings` property added to `ProfileDto`.

---

## 6. Tests

**`ProfileServiceSettingsTests`:**
- `UpdateSettingsAsync_ValidRequest_SavesSerializedJson` — verifies correct JSON is written to `user.UserSettings`
- `UpdateSettingsAsync_UserNotFound_ReturnsFailure`
- `UpdateSettingsAsync_UpdateFails_ReturnsFailure`

**`ApplicationUserClaimsPrincipalFactoryTests`:**
- `GenerateClaims_WithUserSettings_AddsDeserializedSettingsClaim` — verifies round-trip serialization
- `GenerateClaims_WithNullUserSettings_AddsDefaultSettingsClaim` — verifies defaults (Indigo + TopRight) emitted when `UserSettings` is null

---

## Layer Change Summary

| Layer | Changes |
|---|---|
| **Domain** | `ApplicationUser.UserSettings string?` |
| **Contracts** | `ThemePreference`, `SnackbarPosition`, `UserSettingsDto`, `UpdateSettingsRequest`, `AppClaimTypes.UserSettings`, `ProfileDto.Settings` |
| **Application** | `IProfileService.UpdateSettingsAsync` |
| **Infrastructure** | `ProfileService.UpdateSettingsAsync`, `ApplicationUserClaimsPrincipalFactory` updated, EF Core migration |
| **Web** | `AppThemes`, `SnackbarPositionExtensions`, `AdminLayout.razor.cs`, `UserProfile` Settings tab |
| **Tests** | `ProfileServiceSettingsTests`, `ApplicationUserClaimsPrincipalFactoryTests` |
