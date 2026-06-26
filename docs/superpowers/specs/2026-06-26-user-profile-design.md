# User Profile Page — Design Spec

**Date:** 2026-06-26  
**Status:** Approved  

## Overview

Add a `/profile` page to the admin section where any authenticated user (Admin, Manager, or User role) can manage their own avatar, personal data, and password. Navigation to the page is via a "My Profile" menu item in the `UserAvatar` dropdown in the AppBar.

---

## Architecture

Clean Architecture layers touched (Domain is unchanged — `ApplicationUser` already has all required fields):

| Layer | Changes |
|---|---|
| **Contracts** | Add `ProfileDto`, `UpdateProfileRequest`, `ChangePasswordRequest` |
| **Application** | Add `IProfileService` interface, `UpdateProfileRequestValidator`, `ChangePasswordRequestValidator` |
| **Infrastructure** | Add `ProfileService` implementation |
| **Web** | Add `UserProfile.razor/.razor.cs`, `AvatarUpload.razor/.razor.cs`; extract `UserAvatar.razor.cs` code-behind; add DI registrations |

Layer dependency rule is preserved: no outer-layer references from inner layers.

---

## Contracts

### `ProfileDto`
Extends the data exposed by `UserDto` with fields not needed in the user list:

```
Id, Email, FirstName, LastName, PhoneNumber,
BirthDate (DateOnly?), Address, ZipCode, Country,
Avatar (string?), IsActive, Roles, CreatedAt
```

### `UpdateProfileRequest`
```
FirstName (required, max 100)
LastName  (required, max 100)
PhoneNumber (optional)
BirthDate   (optional, DateOnly?)
Address     (optional, max 200)
ZipCode     (optional, max 20)
Country     (optional, max 100)
```

### `ChangePasswordRequest`
```
CurrentPassword  (required)
NewPassword      (required, min 8 chars, complexity matching Identity policy)
ConfirmNewPassword (required, must equal NewPassword)
```

---

## Application — IProfileService

```csharp
Task<ServiceResult<ProfileDto>>  GetProfileAsync(string userId);
Task<ServiceResult>              UpdateProfileAsync(string userId, UpdateProfileRequest request);
Task<ServiceResult>              ChangePasswordAsync(string userId, ChangePasswordRequest request);
Task<ServiceResult<string>>      UpdateAvatarAsync(string userId, Stream imageStream, string fileName, string contentType);
```

`IBrowserFile` is a Blazor-specific type and must not appear on an Application-layer interface. The Web code-behind extracts the stream before calling the service:
```csharp
using var stream = _pendingAvatar.OpenReadStream(maxAllowedSize: 2 * 1024 * 1024);
await ProfileService.UpdateAvatarAsync(userId, stream, _pendingAvatar.Name, _pendingAvatar.ContentType);
```

All methods return `ServiceResult` / `ServiceResult<T>`. No exceptions reach the UI.

---

## Infrastructure — ProfileService

- **`GetProfileAsync`**: `UserManager.FindByIdAsync` → map to `ProfileDto`. Returns `Fail` if user not found.
- **`UpdateProfileAsync`**: find user, update personal fields, call `UserManager.UpdateAsync`. Returns Identity errors on failure.
- **`ChangePasswordAsync`**: `UserManager.ChangePasswordAsync(user, currentPassword, newPassword)`. Wrong current password surfaces as an `IdentityResult` error via `ServiceResult.Errors`.
- **`UpdateAvatarAsync`**: accepts `Stream imageStream, string fileName, string contentType` (no Blazor types in this layer).
  1. Validate: `contentType` must be one of `image/jpeg`, `image/png`, `image/webp`; derive extension from `fileName`.
  2. Determine save path: `{wwwroot}/uploads/avatars/{userId}{ext}`.
  3. Write stream to disk (overwrite if exists). Stream is already size-capped by the caller's `OpenReadStream(maxAllowedSize: 2MB)`.
  4. Update `ApplicationUser.Avatar` with relative URL `/uploads/avatars/{userId}{ext}`.
  5. Returns the URL as `ServiceResult<string>`.
  - Uses `IWebHostEnvironment` to resolve `wwwroot`. No HTTP endpoint needed (Blazor Server runs server-side).

**DI registration**: `ProfileService` registered as `Scoped` in `InfrastructureServiceExtensions.cs`.

---

## Validators

### `UpdateProfileRequestValidator`
- `FirstName`: required, max 100 chars
- `LastName`: required, max 100 chars
- `PhoneNumber`: optional; if provided, matches `^\+?[0-9\s\-\(\)]{7,20}$`
- `BirthDate`: optional; if provided, must be in the past
- `Address`: optional, max 200 chars
- `ZipCode`: optional, max 20 chars
- `Country`: optional, max 100 chars

### `ChangePasswordRequestValidator`
- `CurrentPassword`: required
- `NewPassword`: required, min 8 chars, must contain at least one uppercase, one lowercase, one digit, one non-alphanumeric character (mirrors ASP.NET Core Identity defaults)
- `ConfirmNewPassword`: required, must equal `NewPassword`

---

## Web — Components

### `AvatarUpload.razor` (Shared)

**Location:** `Components/Shared/AvatarUpload.razor`  
**Purpose:** Reusable avatar picker with live preview. No service calls — purely presentational.

**Parameters:**
- `string? AvatarUrl` — current stored avatar URL (displayed if set)
- `string? UserInitials` — fallback text when no avatar (e.g. "JD")
- `EventCallback<IBrowserFile> FileSelected` — fires when user picks a valid file

**Behaviour:**
1. Shows `MudAvatar` (large size) with current image or initials fallback.
2. `MudFileUpload<IBrowserFile>` with `Accept=".jpg,.jpeg,.png,.webp"` and `MaxFileSize` of 2 MB.
3. On file selected: reads up to 512 KB of the stream into a byte array → converts to `data:image/...;base64,...` → updates a local `_previewSrc` string → `StateHasChanged()` → fires `FileSelected`.
4. Preview replaces the current avatar display immediately.

### `UserProfile.razor`

**Location:** `Components/Pages/Profile/UserProfile.razor`  
**Route:** `/profile`  
**Auth:** `@attribute [Authorize]` (all authenticated users)  
**Layout:** `AdminLayout` (default, no override needed)  
**Render mode:** `@rendermode @(new InteractiveServerRenderMode())`

**Page structure:**

```
MudText h4 "My Profile"
│
└─ Header card (MudPaper, pa-6, mb-4)
   ├─ AvatarUpload (left, lg avatar)
   └─ Full name, primary role chip, email (right, read-only)
│
└─ MudTabs
   ├─ Tab "Personal Info"
   │   EditForm (UpdateProfileRequest)
   │     FluentValidationValidator
   │     MudGrid:
   │       FirstName (xs=6), LastName (xs=6)
   │       PhoneNumber (xs=6), BirthDate MudDatePicker (xs=6)
   │       Address (xs=12)
   │       ZipCode (xs=4), Country (xs=8)
   │     MudButton "Save Changes" (submit, loading guard)
   │
   └─ Tab "Change Password"
       EditForm (ChangePasswordRequest)
         FluentValidationValidator
         CurrentPassword, NewPassword, ConfirmNewPassword (all InputType.Password)
         MudButton "Change Password" (submit, loading guard)
```

**Data flow:**
1. `OnInitializedAsync`: get current user ID from `ICurrentUserService`, call `ProfileService.GetProfileAsync`. On failure show `MudAlert` (no tabs rendered).
2. Personal Info submit: if `_pendingAvatar` is set, call `ProfileService.UpdateAvatarAsync` first; on success update `_profileDto.Avatar`. Then call `ProfileService.UpdateProfileAsync`. Show success/error via `INotificationService`.
3. Password submit: call `ProfileService.ChangePasswordAsync`. On success clear the form. Show `ShowErrors` for Identity errors.
4. All submit handlers use `try/finally` to reset loading flags.

### `UserAvatar.razor` — updated

**Change:** Extract `@inject` + `@code` to `UserAvatar.razor.cs` (code-behind), add "My Profile" menu item.

**Updated menu:**
```
MudMenuItem  Person icon    → displays _userName (non-clickable label)
MudMenuItem  ManageAccounts → "My Profile" → Navigation.NavigateTo("/profile")
MudDivider
MudMenuItem  Logout         → Navigation.NavigateTo("/logout", forceLoad: true)
```

---

## Error Handling Summary

| Scenario | Handling |
|---|---|
| Profile load fails | `MudAlert Severity.Error` on page, tabs hidden |
| UpdateProfile Identity error | `Notification.ShowErrors(result.Errors, ...)` |
| ChangePassword wrong current | `Notification.ShowErrors(result.Errors, ...)` |
| Avatar file too large / wrong type | `Notification.ShowError(result.Message)` |
| Avatar IO failure | `Notification.ShowError(result.Message)` |

---

## No Migration Required

`ApplicationUser` already has `Avatar`, `FirstName`, `LastName`, `BirthDate`, `Address`, `ZipCode`, `Country`. `PhoneNumber` is inherited from `IdentityUser`. No schema changes needed.

---

## File Checklist

```
src/MSG.BlazorApp.Contracts/Users/ProfileDto.cs
src/MSG.BlazorApp.Contracts/Users/UpdateProfileRequest.cs
src/MSG.BlazorApp.Contracts/Users/ChangePasswordRequest.cs

src/MSG.BlazorApp.Application/Interfaces/IProfileService.cs
src/MSG.BlazorApp.Application/Validators/UpdateProfileRequestValidator.cs
src/MSG.BlazorApp.Application/Validators/ChangePasswordRequestValidator.cs

src/MSG.BlazorApp.Infrastructure/Services/ProfileService.cs
src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs  (add registration)

src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor
src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor.cs
src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor
src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor.cs
src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor          (add My Profile item, remove @inject/@code)
src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor.cs       (new code-behind)
```
