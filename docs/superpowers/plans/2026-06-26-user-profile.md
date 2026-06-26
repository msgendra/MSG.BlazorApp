# User Profile Page Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a `/profile` page to the admin section where any authenticated user can view and edit their avatar, personal data, and password, reachable from a "My Profile" item in the `UserAvatar` AppBar dropdown.

**Architecture:** Clean Architecture (Domain ← Contracts ← Application ← Infrastructure ← Web). New `IProfileService`/`ProfileService` handle all profile mutations. A reusable `AvatarUpload` shared component handles file picking and preview. The profile page uses `MudTabs` for Personal Info and Change Password sections, with a header card showing the avatar and user summary.

**Tech Stack:** .NET 10, Blazor Server, MudBlazor 9.x, ASP.NET Core Identity (`UserManager<ApplicationUser>`), FluentValidation (Blazored.FluentValidation), xUnit + Moq + FluentAssertions.

## Global Constraints

- Per-page render mode only: `@rendermode @(new InteractiveServerRenderMode())` — never `InteractiveServer` shorthand.
- No `@inject` or `@code` in `.razor` files — all logic in `.razor.cs` partial class with `[Inject]` attributes.
- All service methods return `ServiceResult` / `ServiceResult<T>` — no exceptions to the UI layer.
- Use `INotificationService` for all snackbar feedback — never inject `ISnackbar` directly.
- `MudFileUpload` API (MudBlazor 9.x): use `<CustomContent>` slot with `OnClick="@context.OpenFilePickerAsync"` — there is no `ActivatorContent`.
- `MudDialogInstance` → `IMudDialogInstance` (MudBlazor 9.x).
- `Avatar` stored as `string?` (relative URL) — never `byte[]`.
- Validators are auto-discovered via `AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>()` — no extra DI needed.
- Test helper: `MockHelpers.CreateUserManager()` (not `GetMockUserManager`).
- Test naming pattern: `MethodName_ReturnsX_WhenCondition`.

---

## File Map

| Status | File | Purpose |
|---|---|---|
| CREATE | `src/MSG.BlazorApp.Contracts/Users/ProfileDto.cs` | Profile read DTO (extends UserDto fields with BirthDate, Address, ZipCode, Country, PhoneNumber) |
| CREATE | `src/MSG.BlazorApp.Contracts/Users/UpdateProfileRequest.cs` | Personal data update request |
| CREATE | `src/MSG.BlazorApp.Contracts/Users/ChangePasswordRequest.cs` | Password change request |
| CREATE | `src/MSG.BlazorApp.Application/Interfaces/IProfileService.cs` | Profile service contract |
| CREATE | `src/MSG.BlazorApp.Application/Validators/UpdateProfileRequestValidator.cs` | FluentValidation for profile update |
| CREATE | `src/MSG.BlazorApp.Application/Validators/ChangePasswordRequestValidator.cs` | FluentValidation for password change |
| CREATE | `src/MSG.BlazorApp.Infrastructure/Services/ProfileService.cs` | Profile service implementation |
| MODIFY | `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` | Register `IProfileService → ProfileService` |
| CREATE | `src/MSG.BlazorApp.Web/wwwroot/uploads/avatars/.gitkeep` | Ensure uploads directory is committed |
| CREATE | `src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor` | Reusable avatar picker + preview markup |
| CREATE | `src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor.cs` | Avatar picker logic |
| CREATE | `src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor` | Profile page markup |
| CREATE | `src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor.cs` | Profile page logic |
| MODIFY | `src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor` | Remove `@inject`/`@code`, add "My Profile" menu item |
| CREATE | `src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor.cs` | Extracted code-behind for UserAvatar |
| CREATE | `tests/MSG.BlazorApp.Tests/Validators/UpdateProfileRequestValidatorTests.cs` | Validator unit tests |
| CREATE | `tests/MSG.BlazorApp.Tests/Validators/ChangePasswordRequestValidatorTests.cs` | Validator unit tests |
| CREATE | `tests/MSG.BlazorApp.Tests/Services/ProfileServiceTests.cs` | Service unit tests |

---

## Task 1: Contracts — ProfileDto, UpdateProfileRequest, ChangePasswordRequest

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/Users/ProfileDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/Users/UpdateProfileRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Users/ChangePasswordRequest.cs`

**Interfaces:**
- Produces: `ProfileDto`, `UpdateProfileRequest`, `ChangePasswordRequest` used by Tasks 2, 3, 4, 5.

- [ ] **Step 1: Create ProfileDto**

```csharp
// src/MSG.BlazorApp.Contracts/Users/ProfileDto.cs
namespace MSG.BlazorApp.Contracts.Users;

public class ProfileDto
{
    public string Id { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? PhoneNumber { get; init; }
    public DateOnly? BirthDate { get; init; }
    public string? Address { get; init; }
    public string? ZipCode { get; init; }
    public string? Country { get; init; }
    public string? Avatar { get; init; }
    public bool IsActive { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public string FullName => $"{FirstName} {LastName}".Trim();
}
```

- [ ] **Step 2: Create UpdateProfileRequest**

```csharp
// src/MSG.BlazorApp.Contracts/Users/UpdateProfileRequest.cs
namespace MSG.BlazorApp.Contracts.Users;

public class UpdateProfileRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Address { get; set; }
    public string? ZipCode { get; set; }
    public string? Country { get; set; }
}
```

- [ ] **Step 3: Create ChangePasswordRequest**

```csharp
// src/MSG.BlazorApp.Contracts/Users/ChangePasswordRequest.cs
namespace MSG.BlazorApp.Contracts.Users;

public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
```

- [ ] **Step 4: Build and verify compilation**

```powershell
dotnet build src/MSG.BlazorApp.Contracts/MSG.BlazorApp.Contracts.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Users/ProfileDto.cs \
        src/MSG.BlazorApp.Contracts/Users/UpdateProfileRequest.cs \
        src/MSG.BlazorApp.Contracts/Users/ChangePasswordRequest.cs
git commit -m "feat(contracts): add profile DTOs and requests"
```

---

## Task 2: Application Layer — IProfileService + Validators + Tests

**Files:**
- Create: `src/MSG.BlazorApp.Application/Interfaces/IProfileService.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/UpdateProfileRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/ChangePasswordRequestValidator.cs`
- Create: `tests/MSG.BlazorApp.Tests/Validators/UpdateProfileRequestValidatorTests.cs`
- Create: `tests/MSG.BlazorApp.Tests/Validators/ChangePasswordRequestValidatorTests.cs`

**Interfaces:**
- Consumes: `ProfileDto`, `UpdateProfileRequest`, `ChangePasswordRequest` from Task 1.
- Produces:
  - `IProfileService` with methods:
    - `Task<ServiceResult<ProfileDto>> GetProfileAsync(string userId)`
    - `Task<ServiceResult> UpdateProfileAsync(string userId, UpdateProfileRequest request)`
    - `Task<ServiceResult> ChangePasswordAsync(string userId, ChangePasswordRequest request)`
    - `Task<ServiceResult<string>> UpdateAvatarAsync(string userId, Stream imageStream, string fileName, string contentType)`

- [ ] **Step 1: Write failing validator tests**

```csharp
// tests/MSG.BlazorApp.Tests/Validators/UpdateProfileRequestValidatorTests.cs
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Tests.Validators;

public class UpdateProfileRequestValidatorTests
{
    private readonly UpdateProfileRequestValidator _sut = new();

    [Fact]
    public void Valid_MinimalRequest_Passes()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe" };
        _sut.TestValidate(model).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void FirstName_Required_WhenEmpty(string? value)
    {
        var model = new UpdateProfileRequest { FirstName = value!, LastName = "Doe" };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.FirstName);
    }

    [Fact]
    public void FirstName_ReturnsError_WhenExceeds100Chars()
    {
        var model = new UpdateProfileRequest { FirstName = new string('A', 101), LastName = "Doe" };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.FirstName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void LastName_Required_WhenEmpty(string? value)
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = value! };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.LastName);
    }

    [Fact]
    public void PhoneNumber_Passes_WhenNull()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", PhoneNumber = null };
        _sut.TestValidate(model).ShouldNotHaveValidationErrorFor(x => x.PhoneNumber);
    }

    [Fact]
    public void PhoneNumber_Passes_WhenValidFormat()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", PhoneNumber = "+1 (555) 000-0000" };
        _sut.TestValidate(model).ShouldNotHaveValidationErrorFor(x => x.PhoneNumber);
    }

    [Fact]
    public void PhoneNumber_ReturnsError_WhenInvalidFormat()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", PhoneNumber = "abc" };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.PhoneNumber);
    }

    [Fact]
    public void BirthDate_Passes_WhenInPast()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", BirthDate = new DateOnly(1990, 1, 1) };
        _sut.TestValidate(model).ShouldNotHaveValidationErrorFor(x => x.BirthDate);
    }

    [Fact]
    public void BirthDate_ReturnsError_WhenInFuture()
    {
        var model = new UpdateProfileRequest
        {
            FirstName = "Jane", LastName = "Doe",
            BirthDate = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        };
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.BirthDate);
    }

    [Fact]
    public void BirthDate_Passes_WhenNull()
    {
        var model = new UpdateProfileRequest { FirstName = "Jane", LastName = "Doe", BirthDate = null };
        _sut.TestValidate(model).ShouldNotHaveAnyValidationErrors();
    }
}
```

```csharp
// tests/MSG.BlazorApp.Tests/Validators/ChangePasswordRequestValidatorTests.cs
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Tests.Validators;

public class ChangePasswordRequestValidatorTests
{
    private readonly ChangePasswordRequestValidator _sut = new();

    private static ChangePasswordRequest Valid() => new()
    {
        CurrentPassword = "OldPass1",
        NewPassword = "NewPass1A",
        ConfirmNewPassword = "NewPass1A"
    };

    [Fact]
    public void Valid_Request_Passes()
    {
        _sut.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CurrentPassword_ReturnsError_WhenEmpty()
    {
        var model = Valid();
        model.CurrentPassword = "";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.CurrentPassword);
    }

    [Fact]
    public void NewPassword_ReturnsError_WhenTooShort()
    {
        var model = Valid();
        model.NewPassword = "Short1A";
        model.ConfirmNewPassword = "Short1A";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void NewPassword_ReturnsError_WhenNoUppercase()
    {
        var model = Valid();
        model.NewPassword = "nouppercase1";
        model.ConfirmNewPassword = "nouppercase1";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void NewPassword_ReturnsError_WhenNoDigit()
    {
        var model = Valid();
        model.NewPassword = "NoDigitsHereA";
        model.ConfirmNewPassword = "NoDigitsHereA";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void NewPassword_ReturnsError_WhenNoLowercase()
    {
        var model = Valid();
        model.NewPassword = "NOLOWERCASE1";
        model.ConfirmNewPassword = "NOLOWERCASE1";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void ConfirmNewPassword_ReturnsError_WhenMismatch()
    {
        var model = Valid();
        model.ConfirmNewPassword = "DifferentPass1A";
        _sut.TestValidate(model).ShouldHaveValidationErrorFor(x => x.ConfirmNewPassword);
    }
}
```

- [ ] **Step 2: Run tests — expect compilation failure**

```powershell
dotnet test tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj --filter "FullyQualifiedName~ValidatorTests"
```

Expected: Build error — `UpdateProfileRequestValidator` and `ChangePasswordRequestValidator` not found.

- [ ] **Step 3: Create IProfileService**

```csharp
// src/MSG.BlazorApp.Application/Interfaces/IProfileService.cs
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IProfileService
{
    Task<ServiceResult<ProfileDto>> GetProfileAsync(string userId);
    Task<ServiceResult> UpdateProfileAsync(string userId, UpdateProfileRequest request);
    Task<ServiceResult> ChangePasswordAsync(string userId, ChangePasswordRequest request);
    Task<ServiceResult<string>> UpdateAvatarAsync(string userId, Stream imageStream, string fileName, string contentType);
}
```

- [ ] **Step 4: Create UpdateProfileRequestValidator**

```csharp
// src/MSG.BlazorApp.Application/Validators/UpdateProfileRequestValidator.cs
using FluentValidation;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("First name is required.")
            .MaximumLength(100);

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Last name is required.")
            .MaximumLength(100);

        RuleFor(x => x.PhoneNumber)
            .Matches(@"^\+?[0-9\s\-\(\)]{7,20}$")
            .WithMessage("Invalid phone number format.")
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));

        RuleFor(x => x.BirthDate)
            .Must(d => d < DateOnly.FromDateTime(DateTime.Today))
            .WithMessage("Birth date must be in the past.")
            .When(x => x.BirthDate.HasValue);

        RuleFor(x => x.Address).MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Address));
        RuleFor(x => x.ZipCode).MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.ZipCode));
        RuleFor(x => x.Country).MaximumLength(100).When(x => !string.IsNullOrWhiteSpace(x.Country));
    }
}
```

- [ ] **Step 5: Create ChangePasswordRequestValidator**

```csharp
// src/MSG.BlazorApp.Application/Validators/ChangePasswordRequestValidator.cs
using FluentValidation;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("Current password is required.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("New password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain a lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");

        RuleFor(x => x.ConfirmNewPassword)
            .NotEmpty().WithMessage("Please confirm your new password.")
            .Equal(x => x.NewPassword).WithMessage("Passwords do not match.");
    }
}
```

- [ ] **Step 6: Run tests — expect all pass**

```powershell
dotnet test tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj --filter "FullyQualifiedName~ValidatorTests"
```

Expected: All 15 validator tests pass, 0 failures.

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Application/Interfaces/IProfileService.cs \
        src/MSG.BlazorApp.Application/Validators/UpdateProfileRequestValidator.cs \
        src/MSG.BlazorApp.Application/Validators/ChangePasswordRequestValidator.cs \
        tests/MSG.BlazorApp.Tests/Validators/UpdateProfileRequestValidatorTests.cs \
        tests/MSG.BlazorApp.Tests/Validators/ChangePasswordRequestValidatorTests.cs
git commit -m "feat(application): add IProfileService and profile validators"
```

---

## Task 3: Infrastructure — ProfileService + Tests + DI Registration

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Services/ProfileService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Create: `tests/MSG.BlazorApp.Tests/Services/ProfileServiceTests.cs`

**Interfaces:**
- Consumes:
  - `IProfileService` from Task 2
  - `ProfileDto`, `UpdateProfileRequest`, `ChangePasswordRequest` from Task 1
  - `MockHelpers.CreateUserManager()` from `tests/MSG.BlazorApp.Tests/Helpers/MockHelpers.cs`
- Produces: `ProfileService` implementing `IProfileService`

- [ ] **Step 1: Write failing service tests**

```csharp
// tests/MSG.BlazorApp.Tests/Services/ProfileServiceTests.cs
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Moq;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Services;

public class ProfileServiceTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly Mock<IWebHostEnvironment> _env;
    private readonly ProfileService _sut;

    public ProfileServiceTests()
    {
        _userManager = MockHelpers.CreateUserManager();
        _env = new Mock<IWebHostEnvironment>();
        _sut = new ProfileService(_userManager.Object, _env.Object);
    }

    [Fact]
    public async Task GetProfileAsync_ReturnsDto_WhenUserFound()
    {
        var user = new ApplicationUser
        {
            Id = "1", Email = "jane@example.com",
            FirstName = "Jane", LastName = "Doe", IsActive = true
        };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManager.Setup(m => m.GetRolesAsync(user)).ReturnsAsync(["Admin"]);

        var result = await _sut.GetProfileAsync("1");

        result.Success.Should().BeTrue();
        result.Data!.Email.Should().Be("jane@example.com");
        result.Data.FullName.Should().Be("Jane Doe");
        result.Data.Roles.Should().ContainSingle(r => r == "Admin");
    }

    [Fact]
    public async Task GetProfileAsync_ReturnsFail_WhenUserNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.GetProfileAsync("missing");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task UpdateProfileAsync_UpdatesFields_WhenUserFound()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManager.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);

        var request = new UpdateProfileRequest
        {
            FirstName = "Jane", LastName = "Doe",
            PhoneNumber = "+1 555 000 0000", Address = "123 Main St",
            ZipCode = "10001", Country = "USA",
            BirthDate = new DateOnly(1990, 6, 15)
        };

        var result = await _sut.UpdateProfileAsync("1", request);

        result.Success.Should().BeTrue();
        user.FirstName.Should().Be("Jane");
        user.LastName.Should().Be("Doe");
        user.PhoneNumber.Should().Be("+1 555 000 0000");
        user.BirthDate.Should().Be(new DateOnly(1990, 6, 15));
    }

    [Fact]
    public async Task UpdateProfileAsync_ReturnsFail_WhenUserNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.UpdateProfileAsync("missing", new UpdateProfileRequest { FirstName = "J", LastName = "D" });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task UpdateProfileAsync_ReturnsFail_WhenIdentityFails()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        var error = new IdentityError { Code = "Error", Description = "Update failed." };
        _userManager.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Failed(error));

        var result = await _sut.UpdateProfileAsync("1", new UpdateProfileRequest { FirstName = "J", LastName = "D" });

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e == "Update failed.");
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsOk_WhenSuccess()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManager.Setup(m => m.ChangePasswordAsync(user, "OldPass1", "NewPass1A"))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ChangePasswordAsync("1", new ChangePasswordRequest
        {
            CurrentPassword = "OldPass1",
            NewPassword = "NewPass1A",
            ConfirmNewPassword = "NewPass1A"
        });

        result.Success.Should().BeTrue();
        result.Message.Should().Be("Password changed.");
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsFail_WhenUserNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.ChangePasswordAsync("missing", new ChangePasswordRequest
        {
            CurrentPassword = "x", NewPassword = "y", ConfirmNewPassword = "y"
        });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsFail_WhenPasswordIncorrect()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        var error = new IdentityError { Code = "PasswordMismatch", Description = "Incorrect password." };
        _userManager.Setup(m => m.ChangePasswordAsync(user, "wrong", "NewPass1A"))
            .ReturnsAsync(IdentityResult.Failed(error));

        var result = await _sut.ChangePasswordAsync("1", new ChangePasswordRequest
        {
            CurrentPassword = "wrong",
            NewPassword = "NewPass1A",
            ConfirmNewPassword = "NewPass1A"
        });

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("Incorrect password."));
    }

    [Fact]
    public async Task UpdateAvatarAsync_ReturnsFail_WhenContentTypeInvalid()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await _sut.UpdateAvatarAsync("1", stream, "photo.gif", "image/gif");

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAvatarAsync_ReturnsFail_WhenUserNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);
        _env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());

        using var stream = new MemoryStream([1, 2, 3]);
        var result = await _sut.UpdateAvatarAsync("missing", stream, "photo.jpg", "image/jpeg");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task UpdateAvatarAsync_SavesFile_WhenSuccess()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        try
        {
            var user = new ApplicationUser { Id = "user123" };
            _userManager.Setup(m => m.FindByIdAsync("user123")).ReturnsAsync(user);
            _userManager.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);
            _env.Setup(e => e.WebRootPath).Returns(tempDir);

            using var stream = new MemoryStream([0xFF, 0xD8, 0xFF]);
            var result = await _sut.UpdateAvatarAsync("user123", stream, "photo.jpg", "image/jpeg");

            result.Success.Should().BeTrue();
            result.Data.Should().Be("/uploads/avatars/user123.jpg");
            File.Exists(Path.Combine(tempDir, "uploads", "avatars", "user123.jpg")).Should().BeTrue();
            user.Avatar.Should().Be("/uploads/avatars/user123.jpg");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
```

- [ ] **Step 2: Run tests — expect build failure (ProfileService not found)**

```powershell
dotnet test tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj --filter "FullyQualifiedName~ProfileServiceTests"
```

Expected: Build error — `ProfileService` not found.

- [ ] **Step 3: Create ProfileService**

```csharp
// src/MSG.BlazorApp.Infrastructure/Services/ProfileService.cs
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;

    private static readonly HashSet<string> AllowedContentTypes =
        ["image/jpeg", "image/png", "image/webp"];

    private static readonly Dictionary<string, string> ExtensionMap = new()
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp"
    };

    public ProfileService(UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
    {
        _userManager = userManager;
        _env = env;
    }

    public async Task<ServiceResult<ProfileDto>> GetProfileAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult<ProfileDto>.Fail("User not found.");

        var roles = await _userManager.GetRolesAsync(user);
        return ServiceResult<ProfileDto>.Ok(MapToDto(user, roles));
    }

    public async Task<ServiceResult> UpdateProfileAsync(string userId, UpdateProfileRequest request)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult.Fail("User not found.");

        user.FirstName = request.FirstName;
        user.LastName = request.LastName;
        user.PhoneNumber = request.PhoneNumber;
        user.BirthDate = request.BirthDate;
        user.Address = request.Address;
        user.ZipCode = request.ZipCode;
        user.Country = request.Country;

        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded
            ? ServiceResult.Ok("Profile updated.")
            : ServiceResult.Fail("Failed to update profile.", result.Errors.Select(e => e.Description));
    }

    public async Task<ServiceResult> ChangePasswordAsync(string userId, ChangePasswordRequest request)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult.Fail("User not found.");

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        return result.Succeeded
            ? ServiceResult.Ok("Password changed.")
            : ServiceResult.Fail("Failed to change password.", result.Errors.Select(e => e.Description));
    }

    public async Task<ServiceResult<string>> UpdateAvatarAsync(
        string userId, Stream imageStream, string fileName, string contentType)
    {
        if (!AllowedContentTypes.Contains(contentType))
            return ServiceResult<string>.Fail("Unsupported image type. Use JPEG, PNG, or WebP.");

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult<string>.Fail("User not found.");

        var ext = ExtensionMap[contentType];
        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "avatars");
        Directory.CreateDirectory(uploadsDir);

        var filePath = Path.Combine(uploadsDir, $"{userId}{ext}");
        await using (var fs = File.Create(filePath))
            await imageStream.CopyToAsync(fs);

        var relativeUrl = $"/uploads/avatars/{userId}{ext}";
        user.Avatar = relativeUrl;

        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded
            ? ServiceResult<string>.Ok(relativeUrl, "Avatar updated.")
            : ServiceResult<string>.Fail("Failed to save avatar.", result.Errors.Select(e => e.Description));
    }

    private static ProfileDto MapToDto(ApplicationUser user, IList<string> roles) => new()
    {
        Id = user.Id,
        Email = user.Email ?? string.Empty,
        FirstName = user.FirstName,
        LastName = user.LastName,
        PhoneNumber = user.PhoneNumber,
        BirthDate = user.BirthDate,
        Address = user.Address,
        ZipCode = user.ZipCode,
        Country = user.Country,
        Avatar = user.Avatar,
        IsActive = user.IsActive,
        Roles = roles.ToList(),
        CreatedAt = user.CreatedAt
    };
}
```

- [ ] **Step 4: Register ProfileService in DI**

In `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, add after the existing `services.AddScoped<IRoleService, RoleService>();` line:

```csharp
services.AddScoped<IProfileService, ProfileService>();
```

Also add the using at the top if not present (it's in the same namespace so likely not needed, but verify).

- [ ] **Step 5: Run service tests — expect all pass**

```powershell
dotnet test tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj --filter "FullyQualifiedName~ProfileServiceTests"
```

Expected: All 9 service tests pass, 0 failures.

- [ ] **Step 6: Run full test suite to check for regressions**

```powershell
dotnet test MSG.BlazorApp.slnx
```

Expected: All tests pass.

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/ProfileService.cs \
        src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs \
        tests/MSG.BlazorApp.Tests/Services/ProfileServiceTests.cs
git commit -m "feat(infrastructure): add ProfileService with avatar upload and DI registration"
```

---

## Task 4: AvatarUpload Shared Component

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor.cs`
- Create: `src/MSG.BlazorApp.Web/wwwroot/uploads/avatars/.gitkeep`

**Interfaces:**
- Produces:
  - Parameters: `string? AvatarUrl`, `string? UserInitials`, `EventCallback<IBrowserFile> FileSelected`
  - Internal: `_previewSrc` (base64 data URI displayed after file pick)

- [ ] **Step 1: Create wwwroot uploads directory placeholder**

```bash
mkdir -p src/MSG.BlazorApp.Web/wwwroot/uploads/avatars
touch src/MSG.BlazorApp.Web/wwwroot/uploads/avatars/.gitkeep
```

Add `/uploads/avatars/*` to `.gitignore` to prevent uploaded images from being committed, but keep the directory via `.gitkeep`.

Check if `.gitignore` exists at project root. Add these lines:

```
# User avatar uploads
src/MSG.BlazorApp.Web/wwwroot/uploads/avatars/*
!src/MSG.BlazorApp.Web/wwwroot/uploads/avatars/.gitkeep
```

- [ ] **Step 2: Create AvatarUpload.razor**

```razor
@* src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor *@

<div class="d-flex flex-column align-center gap-2">
    <MudAvatar Style="width:96px;height:96px;font-size:2.5rem;">
        @if (!string.IsNullOrEmpty(_previewSrc ?? AvatarUrl))
        {
            <MudImage Src="@(_previewSrc ?? AvatarUrl)" Alt="Avatar" />
        }
        else
        {
            @(UserInitials ?? "?")
        }
    </MudAvatar>

    <MudFileUpload T="IBrowserFile"
                   Accept=".jpg,.jpeg,.png,.webp"
                   MaxFileSize="@(2L * 1024 * 1024)"
                   FilesChanged="OnFileSelected">
        <CustomContent>
            <MudButton Variant="Variant.Text"
                       Color="Color.Primary"
                       Size="Size.Small"
                       StartIcon="@Icons.Material.Filled.PhotoCamera"
                       OnClick="@context.OpenFilePickerAsync">
                Change Photo
            </MudButton>
        </CustomContent>
        <SelectedTemplate />
    </MudFileUpload>
</div>
```

- [ ] **Step 3: Create AvatarUpload.razor.cs**

```csharp
// src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace MSG.BlazorApp.Web.Components.Shared;

public partial class AvatarUpload
{
    [Parameter] public string? AvatarUrl { get; set; }
    [Parameter] public string? UserInitials { get; set; }
    [Parameter] public EventCallback<IBrowserFile> FileSelected { get; set; }

    private string? _previewSrc;

    private async Task OnFileSelected(IBrowserFile file)
    {
        const long maxPreviewBytes = 2L * 1024 * 1024;
        try
        {
            using var stream = file.OpenReadStream(maxAllowedSize: maxPreviewBytes);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            _previewSrc = $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";
        }
        catch
        {
            _previewSrc = null;
        }
        await FileSelected.InvokeAsync(file);
    }
}
```

- [ ] **Step 4: Build Web project**

```powershell
dotnet build src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor \
        src/MSG.BlazorApp.Web/Components/Shared/AvatarUpload.razor.cs \
        src/MSG.BlazorApp.Web/wwwroot/uploads/avatars/.gitkeep \
        .gitignore
git commit -m "feat(web): add reusable AvatarUpload component"
```

---

## Task 5: UserProfile Page

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor.cs`

**Interfaces:**
- Consumes:
  - `IProfileService.GetProfileAsync(string userId) → ServiceResult<ProfileDto>`
  - `IProfileService.UpdateProfileAsync(string userId, UpdateProfileRequest) → ServiceResult`
  - `IProfileService.ChangePasswordAsync(string userId, ChangePasswordRequest) → ServiceResult`
  - `IProfileService.UpdateAvatarAsync(string userId, Stream, string fileName, string contentType) → ServiceResult<string>`
  - `ICurrentUserService.UserId → string?`
  - `INotificationService.ShowSuccess/ShowError/ShowErrors`
  - `AvatarUpload` component: params `AvatarUrl`, `UserInitials`, `FileSelected`
  - `UpdateProfileRequest`, `ChangePasswordRequest`, `ProfileDto` from Tasks 1/2

- [ ] **Step 1: Create UserProfile.razor**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor *@
@page "/profile"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize]

<PageTitle>My Profile</PageTitle>

<MudText Typo="Typo.h4" Class="mb-4">My Profile</MudText>

@if (_loadError)
{
    <MudAlert Severity="Severity.Error" Class="mb-4">
        Failed to load your profile. Please refresh the page.
    </MudAlert>
}
else if (_profile is null)
{
    <MudProgressCircular Indeterminate="true" />
}
else
{
    <MudPaper Elevation="2" Class="pa-6 mb-4">
        <MudGrid AlignItems="AlignItems.Center">
            <MudItem xs="12" sm="3" Class="d-flex justify-center">
                <AvatarUpload AvatarUrl="@_profile.Avatar"
                              UserInitials="@(_profile.FullName.Length > 0 ? _profile.FullName[..1].ToUpper() : "?")"
                              FileSelected="OnAvatarFileSelected" />
            </MudItem>
            <MudItem xs="12" sm="9">
                <MudText Typo="Typo.h5">@_profile.FullName</MudText>
                <MudText Typo="Typo.body2" Color="Color.Secondary" Class="mb-2">@_profile.Email</MudText>
                @foreach (var role in _profile.Roles)
                {
                    <MudChip T="string" Size="Size.Small" Color="Color.Primary" Class="mr-1">@role</MudChip>
                }
            </MudItem>
        </MudGrid>
    </MudPaper>

    <MudTabs Elevation="2" Rounded="true" PanelClass="pa-6">
        <MudTabPanel Text="Personal Info" Icon="@Icons.Material.Filled.Person">
            <EditForm Model="_profileModel" OnValidSubmit="HandleUpdateProfile">
                <FluentValidationValidator />
                <MudGrid>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_profileModel.FirstName"
                                      Label="First Name" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.FirstName)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_profileModel.LastName"
                                      Label="Last Name" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.LastName)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_profileModel.PhoneNumber"
                                      Label="Phone Number" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.PhoneNumber)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudDatePicker @bind-Date="_birthDate"
                                       Label="Birth Date" Variant="Variant.Outlined"
                                       DateFormat="yyyy-MM-dd"
                                       MaxDate="@DateTime.Today.AddDays(-1)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_profileModel.Address"
                                      Label="Address" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.Address)" />
                    </MudItem>
                    <MudItem xs="12" sm="4">
                        <MudTextField @bind-Value="_profileModel.ZipCode"
                                      Label="Zip Code" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.ZipCode)" />
                    </MudItem>
                    <MudItem xs="12" sm="8">
                        <MudTextField @bind-Value="_profileModel.Country"
                                      Label="Country" Variant="Variant.Outlined"
                                      For="@(() => _profileModel.Country)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudButton ButtonType="ButtonType.Submit"
                                   Variant="Variant.Filled" Color="Color.Primary"
                                   Disabled="_savingProfile">
                            @(_savingProfile ? "Saving..." : "Save Changes")
                        </MudButton>
                    </MudItem>
                </MudGrid>
            </EditForm>
        </MudTabPanel>

        <MudTabPanel Text="Change Password" Icon="@Icons.Material.Filled.Lock">
            <EditForm Model="_passwordModel" OnValidSubmit="HandleChangePassword">
                <FluentValidationValidator />
                <MudGrid>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_passwordModel.CurrentPassword"
                                      Label="Current Password" InputType="InputType.Password"
                                      Variant="Variant.Outlined"
                                      For="@(() => _passwordModel.CurrentPassword)" />
                    </MudItem>
                    <MudItem xs="12" />
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_passwordModel.NewPassword"
                                      Label="New Password" InputType="InputType.Password"
                                      Variant="Variant.Outlined"
                                      For="@(() => _passwordModel.NewPassword)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_passwordModel.ConfirmNewPassword"
                                      Label="Confirm New Password" InputType="InputType.Password"
                                      Variant="Variant.Outlined"
                                      For="@(() => _passwordModel.ConfirmNewPassword)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudButton ButtonType="ButtonType.Submit"
                                   Variant="Variant.Filled" Color="Color.Primary"
                                   Disabled="_savingPassword">
                            @(_savingPassword ? "Changing..." : "Change Password")
                        </MudButton>
                    </MudItem>
                </MudGrid>
            </EditForm>
        </MudTabPanel>
    </MudTabs>
}
```

- [ ] **Step 2: Create UserProfile.razor.cs**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Profile;

public partial class UserProfile
{
    [Inject] private IProfileService ProfileService { get; set; } = default!;
    [Inject] private ICurrentUserService CurrentUser { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;

    private ProfileDto? _profile;
    private bool _loadError;
    private bool _savingProfile;
    private bool _savingPassword;
    private IBrowserFile? _pendingAvatar;

    private readonly UpdateProfileRequest _profileModel = new();
    private readonly ChangePasswordRequest _passwordModel = new();

    private DateTime? _birthDate
    {
        get => _profileModel.BirthDate.HasValue
            ? _profileModel.BirthDate.Value.ToDateTime(TimeOnly.MinValue)
            : null;
        set => _profileModel.BirthDate = value.HasValue
            ? DateOnly.FromDateTime(value.Value)
            : null;
    }

    protected override async Task OnInitializedAsync()
    {
        var userId = CurrentUser.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            _loadError = true;
            return;
        }

        var result = await ProfileService.GetProfileAsync(userId);
        if (!result.Success || result.Data is null)
        {
            _loadError = true;
            return;
        }

        _profile = result.Data;
        _profileModel.FirstName = _profile.FirstName ?? string.Empty;
        _profileModel.LastName = _profile.LastName ?? string.Empty;
        _profileModel.PhoneNumber = _profile.PhoneNumber;
        _profileModel.BirthDate = _profile.BirthDate;
        _profileModel.Address = _profile.Address;
        _profileModel.ZipCode = _profile.ZipCode;
        _profileModel.Country = _profile.Country;
    }

    private void OnAvatarFileSelected(IBrowserFile file) => _pendingAvatar = file;

    private async Task HandleUpdateProfile()
    {
        _savingProfile = true;
        try
        {
            var userId = CurrentUser.UserId!;

            if (_pendingAvatar is not null)
            {
                using var stream = _pendingAvatar.OpenReadStream(maxAllowedSize: 2L * 1024 * 1024);
                var avatarResult = await ProfileService.UpdateAvatarAsync(
                    userId, stream, _pendingAvatar.Name, _pendingAvatar.ContentType);

                if (!avatarResult.Success)
                {
                    Notification.ShowError(avatarResult.Message ?? "Failed to upload avatar.");
                    return;
                }
                _pendingAvatar = null;
            }

            var result = await ProfileService.UpdateProfileAsync(userId, _profileModel);
            if (result.Success)
                Notification.ShowSuccess(result.Message ?? "Profile updated.");
            else
                Notification.ShowErrors(result.Errors, result.Message ?? "Failed to update profile.");
        }
        finally
        {
            _savingProfile = false;
        }
    }

    private async Task HandleChangePassword()
    {
        _savingPassword = true;
        try
        {
            var result = await ProfileService.ChangePasswordAsync(CurrentUser.UserId!, _passwordModel);
            if (result.Success)
            {
                Notification.ShowSuccess(result.Message ?? "Password changed.");
                _passwordModel.CurrentPassword = string.Empty;
                _passwordModel.NewPassword = string.Empty;
                _passwordModel.ConfirmNewPassword = string.Empty;
            }
            else
            {
                Notification.ShowErrors(result.Errors, result.Message ?? "Failed to change password.");
            }
        }
        finally
        {
            _savingPassword = false;
        }
    }
}
```

- [ ] **Step 3: Build Web project**

```powershell
dotnet build src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj
```

Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor \
        src/MSG.BlazorApp.Web/Components/Pages/Profile/UserProfile.razor.cs
git commit -m "feat(web): add UserProfile page with personal info and password tabs"
```

---

## Task 6: UserAvatar Dropdown — Code-Behind + My Profile Item

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor.cs`

**Interfaces:**
- Consumes: `NavigationManager.NavigateTo("/profile")` (new), `NavigationManager.NavigateTo("/logout", forceLoad: true)` (existing)

Current `UserAvatar.razor` has `@inject` directives and a `@code` block — both must move to the code-behind. The menu gains one new item.

- [ ] **Step 1: Create UserAvatar.razor.cs**

```csharp
// src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace MSG.BlazorApp.Web.Components.Shared;

public partial class UserAvatar
{
    [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private string? _userName;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthStateProvider.GetAuthenticationStateAsync();
        _userName = auth.User.Identity?.Name;
    }

    private void NavigateToProfile() => Navigation.NavigateTo("/profile");
    private void Logout() => Navigation.NavigateTo("/logout", forceLoad: true);
}
```

- [ ] **Step 2: Replace UserAvatar.razor — remove @inject/@code, add My Profile item**

Replace the entire file content with:

```razor
@* src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor *@

<MudMenu AnchorOrigin="Origin.BottomRight" TransformOrigin="Origin.TopRight">
    <ActivatorContent>
        <MudAvatar Color="Color.Secondary" Size="Size.Small" Class="cursor-pointer">
            @(_userName?.Substring(0, 1).ToUpper() ?? "?")
        </MudAvatar>
    </ActivatorContent>
    <ChildContent>
        <MudMenuItem Icon="@Icons.Material.Filled.Person">@_userName</MudMenuItem>
        <MudMenuItem Icon="@Icons.Material.Filled.ManageAccounts" OnClick="NavigateToProfile">My Profile</MudMenuItem>
        <MudDivider />
        <MudMenuItem Icon="@Icons.Material.Filled.Logout" OnClick="Logout">Logout</MudMenuItem>
    </ChildContent>
</MudMenu>
```

- [ ] **Step 3: Build and run full test suite**

```powershell
dotnet build MSG.BlazorApp.slnx
dotnet test MSG.BlazorApp.slnx
```

Expected: Build succeeded, all tests pass.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor \
        src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor.cs
git commit -m "feat(web): extract UserAvatar code-behind and add My Profile menu item"
```

---

## Verification Checklist

After all tasks complete, verify the following manually by running the app (`dotnet run --project src/MSG.BlazorApp.Web`):

- [ ] Log in as `admin@msgapp.com` / `Admin@123456`
- [ ] Click the avatar in the top-right → "My Profile" item appears
- [ ] Clicking "My Profile" navigates to `/profile`
- [ ] Profile header shows correct name, email, and role chip
- [ ] Personal Info tab is pre-populated with existing data
- [ ] Changing first/last name and clicking "Save Changes" shows success snackbar
- [ ] Clicking "Change Photo", picking a JPEG/PNG → preview updates immediately in the avatar
- [ ] Submitting with a pending avatar saves the image to `wwwroot/uploads/avatars/` and updates the displayed avatar
- [ ] Change Password tab: entering wrong current password shows Identity error from snackbar
- [ ] Change Password tab: entering mismatched passwords shows FluentValidation field error
- [ ] Change Password tab: valid change shows success snackbar and clears the form
- [ ] Navigating directly to `/profile` while not logged in redirects to `/login`
