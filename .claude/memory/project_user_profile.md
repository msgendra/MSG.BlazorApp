# User Profile Feature

UserProfile page added at `/profile` — accessible to all authenticated users. Reached via "My Profile" item in the UserAvatar AppBar dropdown.

## Key files

- `src/MSG.BlazorApp.Contracts/Users/ProfileDto.cs` — profile read DTO (extends UserDto with BirthDate, Address, ZipCode, Country, PhoneNumber)
- `src/MSG.BlazorApp.Contracts/Users/UpdateProfileRequest.cs` — personal data update
- `src/MSG.BlazorApp.Contracts/Users/ChangePasswordRequest.cs` — password change
- `src/MSG.BlazorApp.Application/Interfaces/IProfileService.cs` — GetProfile, UpdateProfile, ChangePassword, UpdateAvatar
- `src/MSG.BlazorApp.Application/Validators/UpdateProfileRequestValidator.cs`
- `src/MSG.BlazorApp.Application/Validators/ChangePasswordRequestValidator.cs`
- `src/MSG.BlazorApp.Infrastructure/Services/ProfileService.cs` — uses UserManager + IWebHostEnvironment
- `src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor` + `.razor.cs` — tabbed page
- `src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor` + `.razor.cs` — reusable avatar picker
- `src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor.cs` — extracted code-behind (was @code block)

## Avatar storage
- Files saved to `wwwroot/uploads/avatars/{userId}.{ext}` via IWebHostEnvironment
- `ApplicationUser.Avatar` stores the relative URL e.g. `/uploads/avatars/user123.jpg`
- `.gitignore` excludes uploads except `.gitkeep`
- No HTTP endpoint needed — Blazor Server writes to disk directly

## MudBlazor 9.x gotchas
- `MudTabs` has no `PanelClass` attribute — add `Class` on each `MudTabPanel` instead
- `MudGrid` has no `AlignItems` attribute — use CSS utility classes or remove it
- `MudFileUpload` uses `<CustomContent>` slot (not `ActivatorContent`) with `OnClick="@context.OpenFilePickerAsync"`

## IBrowserFile / Clean Architecture rule
`IBrowserFile` is a Blazor type — must NOT appear on Application-layer interfaces. The service signature is:
`UpdateAvatarAsync(string userId, Stream imageStream, string fileName, string contentType)`
The Web code-behind calls `file.OpenReadStream(maxAllowedSize: 2MB)` before passing to the service.

## DateOnly bridge
`MudDatePicker` uses `DateTime?`. Bridge property in code-behind converts to/from `DateOnly?` on `UpdateProfileRequest.BirthDate`.
