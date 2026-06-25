# MSG.BlazorApp Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a production-ready .NET 10 MudBlazor Admin application with Clean Architecture, ASP.NET Core Identity, PostgreSQL, and full User Management CRUD.

**Architecture:** Five-layer Clean Architecture (Domain → Contracts → Application → Infrastructure → Web) plus a unit test project. No global render mode; all admin pages use `@rendermode InteractiveServer`. Auth pages also use InteractiveServer. Services return `ServiceResult<T>`—no exceptions bubble to the UI.

**Tech Stack:** .NET 10, Blazor Web App, MudBlazor, ASP.NET Core Identity, EF Core + Npgsql (PostgreSQL), Serilog, FluentValidation + Blazored.FluentValidation, xUnit + Moq + FluentAssertions.

## Global Constraints

- Target framework: `net10.0`
- Solution format: `.slnx` (`MSG.BlazorApp.slnx`)
- No global render mode on `<Routes>` — per-page `@rendermode InteractiveServer`
- `AddIdentity<ApplicationUser, ApplicationRole>()` — NOT `AddDefaultIdentity`
- `AddCascadingAuthenticationState()` in Program.cs — no `<CascadingAuthenticationState>` wrapper
- All table names strip `AspNet` prefix via `ToTable()` in `OnModelCreating`
- All services return `ServiceResult` / `ServiceResult<T>` — never throw to UI
- FluentValidation in Blazor via `Blazored.FluentValidation` (`<FluentValidationValidator />`)
- Serilog two-stage bootstrap pattern (CreateBootstrapLogger → full config from appsettings.json)
- Avatar stored as `string?` (path or URL, not byte[])
- Roles: `Admin`, `Manager`, `User` — seeded on startup with default admin user

---

### Task 1: Solution Scaffold

**Files:**
- Create: `MSG.BlazorApp.slnx`
- Create: `src/MSG.BlazorApp.Domain/MSG.BlazorApp.Domain.csproj`
- Create: `src/MSG.BlazorApp.Contracts/MSG.BlazorApp.Contracts.csproj`
- Create: `src/MSG.BlazorApp.Application/MSG.BlazorApp.Application.csproj`
- Create: `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`
- Create: `src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj`
- Create: `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj`

**Interfaces:**
- Produces: compilable empty solution with all project references wired

- [ ] **Step 1: Create solution and projects**

```powershell
cd G:\Development\Personal\Projects\MSG.BlazorApp

dotnet new sln --name MSG.BlazorApp --format slnx

dotnet new classlib -n MSG.BlazorApp.Domain    -o src/MSG.BlazorApp.Domain    -f net10.0
dotnet new classlib -n MSG.BlazorApp.Contracts -o src/MSG.BlazorApp.Contracts -f net10.0
dotnet new classlib -n MSG.BlazorApp.Application -o src/MSG.BlazorApp.Application -f net10.0
dotnet new classlib -n MSG.BlazorApp.Infrastructure -o src/MSG.BlazorApp.Infrastructure -f net10.0
dotnet new blazorwasm --no-https -n MSG.BlazorApp.Web -o src/MSG.BlazorApp.Web -f net10.0
dotnet new xunit -n MSG.BlazorApp.Tests -o tests/MSG.BlazorApp.Tests -f net10.0
```

Wait — use `blazor` template, not `blazorwasm`:

```powershell
Remove-Item src/MSG.BlazorApp.Web -Recurse -Force
dotnet new blazor -n MSG.BlazorApp.Web -o src/MSG.BlazorApp.Web -f net10.0 --interactivity Server --auth None --no-https
```

- [ ] **Step 2: Add projects to solution**

```powershell
dotnet sln MSG.BlazorApp.slnx add src/MSG.BlazorApp.Domain/MSG.BlazorApp.Domain.csproj
dotnet sln MSG.BlazorApp.slnx add src/MSG.BlazorApp.Contracts/MSG.BlazorApp.Contracts.csproj
dotnet sln MSG.BlazorApp.slnx add src/MSG.BlazorApp.Application/MSG.BlazorApp.Application.csproj
dotnet sln MSG.BlazorApp.slnx add src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj
dotnet sln MSG.BlazorApp.slnx add src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj
dotnet sln MSG.BlazorApp.slnx add tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj
```

- [ ] **Step 3: Add project references**

```powershell
# Contracts references Domain
dotnet add src/MSG.BlazorApp.Contracts reference src/MSG.BlazorApp.Domain

# Application references Domain + Contracts
dotnet add src/MSG.BlazorApp.Application reference src/MSG.BlazorApp.Domain
dotnet add src/MSG.BlazorApp.Application reference src/MSG.BlazorApp.Contracts

# Infrastructure references Application
dotnet add src/MSG.BlazorApp.Infrastructure reference src/MSG.BlazorApp.Application

# Web references Infrastructure (pulls Application/Contracts/Domain transitively)
dotnet add src/MSG.BlazorApp.Web reference src/MSG.BlazorApp.Infrastructure

# Tests references Application + Infrastructure + Domain
dotnet add tests/MSG.BlazorApp.Tests reference src/MSG.BlazorApp.Application
dotnet add tests/MSG.BlazorApp.Tests reference src/MSG.BlazorApp.Infrastructure
dotnet add tests/MSG.BlazorApp.Tests reference src/MSG.BlazorApp.Domain
dotnet add tests/MSG.BlazorApp.Tests reference src/MSG.BlazorApp.Contracts
```

- [ ] **Step 4: Add NuGet packages**

```powershell
# Domain
dotnet add src/MSG.BlazorApp.Domain package Microsoft.Extensions.Identity.Core

# Application
dotnet add src/MSG.BlazorApp.Application package FluentValidation
dotnet add src/MSG.BlazorApp.Application package FluentValidation.DependencyInjectionExtensions
dotnet add src/MSG.BlazorApp.Application package Microsoft.EntityFrameworkCore
dotnet add src/MSG.BlazorApp.Application package Microsoft.Extensions.Identity.Core

# Infrastructure
dotnet add src/MSG.BlazorApp.Infrastructure package Microsoft.AspNetCore.Identity.EntityFrameworkCore
dotnet add src/MSG.BlazorApp.Infrastructure package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add src/MSG.BlazorApp.Infrastructure package Serilog.AspNetCore
dotnet add src/MSG.BlazorApp.Infrastructure package Serilog.Sinks.File
dotnet add src/MSG.BlazorApp.Infrastructure package Serilog.Settings.Configuration

# Web
dotnet add src/MSG.BlazorApp.Web package MudBlazor
dotnet add src/MSG.BlazorApp.Web package Blazored.FluentValidation

# Tests
dotnet add tests/MSG.BlazorApp.Tests package Moq
dotnet add tests/MSG.BlazorApp.Tests package FluentAssertions
dotnet add tests/MSG.BlazorApp.Tests package FluentValidation.TestHelper
dotnet add tests/MSG.BlazorApp.Tests package Microsoft.AspNetCore.Identity
dotnet add tests/MSG.BlazorApp.Tests package Microsoft.Extensions.Identity.Core
```

- [ ] **Step 5: Verify build**

```powershell
dotnet build MSG.BlazorApp.slnx
```

Expected: `Build succeeded` with 0 errors (warnings OK).

- [ ] **Step 6: Delete boilerplate files from Web project**

Delete generated pages/components that will be replaced:
```powershell
Remove-Item src/MSG.BlazorApp.Web/Components/Pages -Recurse -Force
Remove-Item src/MSG.BlazorApp.Web/Components/Layout -Recurse -Force
```

- [ ] **Step 7: Commit**

```powershell
git add -A
git commit -m "chore: scaffold solution with 5 src projects and tests"
```

---

### Task 2: Domain Layer

**Files:**
- Delete: `src/MSG.BlazorApp.Domain/Class1.cs`
- Create: `src/MSG.BlazorApp.Domain/Interfaces/IAuditableEntity.cs`
- Create: `src/MSG.BlazorApp.Domain/Common/AuditableEntity.cs`
- Create: `src/MSG.BlazorApp.Domain/Entities/ApplicationUser.cs`
- Create: `src/MSG.BlazorApp.Domain/Entities/ApplicationRole.cs`

**Interfaces:**
- Produces: `IAuditableEntity`, `AuditableEntity`, `ApplicationUser : IdentityUser`, `ApplicationRole : IdentityRole`

- [ ] **Step 1: Create IAuditableEntity**

`src/MSG.BlazorApp.Domain/Interfaces/IAuditableEntity.cs`:
```csharp
namespace MSG.BlazorApp.Domain.Interfaces;

public interface IAuditableEntity
{
    DateTime CreatedAt { get; set; }
    string? CreatedBy { get; set; }
    DateTime UpdatedAt { get; set; }
    string? UpdatedBy { get; set; }
}
```

- [ ] **Step 2: Create AuditableEntity**

`src/MSG.BlazorApp.Domain/Common/AuditableEntity.cs`:
```csharp
using MSG.BlazorApp.Domain.Interfaces;

namespace MSG.BlazorApp.Domain.Common;

public abstract class AuditableEntity : IAuditableEntity
{
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
```

- [ ] **Step 3: Create ApplicationUser**

`src/MSG.BlazorApp.Domain/Entities/ApplicationUser.cs`:
```csharp
using Microsoft.AspNetCore.Identity;
using MSG.BlazorApp.Domain.Interfaces;

namespace MSG.BlazorApp.Domain.Entities;

public class ApplicationUser : IdentityUser, IAuditableEntity
{
    [PersonalData]
    public string? FirstName { get; set; }

    [PersonalData]
    public string? LastName { get; set; }

    [PersonalData]
    public DateOnly? BirthDate { get; set; }

    [PersonalData]
    public string? Address { get; set; }

    [PersonalData]
    public string? ZipCode { get; set; }

    [PersonalData]
    public string? Country { get; set; }

    public string? Avatar { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
}
```

- [ ] **Step 4: Create ApplicationRole**

`src/MSG.BlazorApp.Domain/Entities/ApplicationRole.cs`:
```csharp
using Microsoft.AspNetCore.Identity;

namespace MSG.BlazorApp.Domain.Entities;

public class ApplicationRole : IdentityRole
{
    public ApplicationRole() { }
    public ApplicationRole(string roleName) : base(roleName) { }
    public string? Description { get; set; }
}
```

- [ ] **Step 5: Delete Class1.cs**

```powershell
Remove-Item src/MSG.BlazorApp.Domain/Class1.cs
```

- [ ] **Step 6: Build**

```powershell
dotnet build src/MSG.BlazorApp.Domain
```

Expected: `Build succeeded`.

- [ ] **Step 7: Commit**

```powershell
git add src/MSG.BlazorApp.Domain/
git commit -m "feat(domain): add IAuditableEntity, ApplicationUser, ApplicationRole"
```

---

### Task 3: Contracts Layer

**Files:**
- Delete: `src/MSG.BlazorApp.Contracts/Class1.cs`
- Create: `src/MSG.BlazorApp.Contracts/Common/ServiceResult.cs`
- Create: `src/MSG.BlazorApp.Contracts/Common/PagedResult.cs`
- Create: `src/MSG.BlazorApp.Contracts/Auth/LoginRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Auth/RegisterRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Auth/ForgotPasswordRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Auth/ResetPasswordRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Users/UserDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/Users/CreateUserRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Users/UpdateUserRequest.cs`

**Interfaces:**
- Produces: All DTOs and `ServiceResult<T>` / `PagedResult<T>` consumed by Application layer

- [ ] **Step 1: Create ServiceResult**

`src/MSG.BlazorApp.Contracts/Common/ServiceResult.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.Common;

public class ServiceResult
{
    public bool Success { get; init; }
    public string? Message { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];

    public static ServiceResult Ok(string? message = null) =>
        new() { Success = true, Message = message };

    public static ServiceResult Fail(string message, IEnumerable<string>? errors = null) =>
        new() { Success = false, Message = message, Errors = errors?.ToList() ?? [] };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; init; }

    public static ServiceResult<T> Ok(T data, string? message = null) =>
        new() { Success = true, Data = data, Message = message };

    public new static ServiceResult<T> Fail(string message, IEnumerable<string>? errors = null) =>
        new() { Success = false, Message = message, Errors = errors?.ToList() ?? [] };
}
```

- [ ] **Step 2: Create PagedResult**

`src/MSG.BlazorApp.Contracts/Common/PagedResult.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.Common;

public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}
```

- [ ] **Step 3: Create Auth DTOs**

`src/MSG.BlazorApp.Contracts/Auth/LoginRequest.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.Auth;

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool RememberMe { get; set; }
}
```

`src/MSG.BlazorApp.Contracts/Auth/RegisterRequest.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.Auth;

public class RegisterRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}
```

`src/MSG.BlazorApp.Contracts/Auth/ForgotPasswordRequest.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.Auth;

public class ForgotPasswordRequest
{
    public string Email { get; set; } = string.Empty;
}
```

`src/MSG.BlazorApp.Contracts/Auth/ResetPasswordRequest.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.Auth;

public class ResetPasswordRequest
{
    public string Email { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}
```

- [ ] **Step 4: Create User DTOs**

`src/MSG.BlazorApp.Contracts/Users/UserDto.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.Users;

public class UserDto
{
    public string Id { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string FullName => $"{FirstName} {LastName}".Trim();
    public string? Avatar { get; init; }
    public bool IsActive { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = [];
    public DateTime CreatedAt { get; init; }
}
```

`src/MSG.BlazorApp.Contracts/Users/CreateUserRequest.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.Users;

public class CreateUserRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
}
```

`src/MSG.BlazorApp.Contracts/Users/UpdateUserRequest.cs`:
```csharp
namespace MSG.BlazorApp.Contracts.Users;

public class UpdateUserRequest
{
    public string Id { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? ZipCode { get; set; }
    public string? Country { get; set; }
    public DateOnly? BirthDate { get; set; }
    public bool IsActive { get; set; }
    public string Role { get; set; } = "User";
}
```

- [ ] **Step 5: Delete Class1.cs**

```powershell
Remove-Item src/MSG.BlazorApp.Contracts/Class1.cs
```

- [ ] **Step 6: Build**

```powershell
dotnet build src/MSG.BlazorApp.Contracts
```

Expected: `Build succeeded`.

- [ ] **Step 7: Commit**

```powershell
git add src/MSG.BlazorApp.Contracts/
git commit -m "feat(contracts): add DTOs, ServiceResult, PagedResult"
```

---

### Task 4: Application Layer — Interfaces & Validators

**Files:**
- Delete: `src/MSG.BlazorApp.Application/Class1.cs`
- Create: `src/MSG.BlazorApp.Application/Interfaces/IAuthService.cs`
- Create: `src/MSG.BlazorApp.Application/Interfaces/IUserService.cs`
- Create: `src/MSG.BlazorApp.Application/Interfaces/IRoleService.cs`
- Create: `src/MSG.BlazorApp.Application/Interfaces/IEmailSender.cs`
- Create: `src/MSG.BlazorApp.Application/Interfaces/ICurrentUserService.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/LoginRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/RegisterRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/ForgotPasswordRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/ResetPasswordRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/CreateUserRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/UpdateUserRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Extensions/ApplicationServiceExtensions.cs`

**Interfaces:**
- Produces: All service interfaces and validators consumed by Infrastructure + Web

- [ ] **Step 1: Create service interfaces**

`src/MSG.BlazorApp.Application/Interfaces/ICurrentUserService.cs`:
```csharp
namespace MSG.BlazorApp.Application.Interfaces;

public interface ICurrentUserService
{
    string? UserId { get; }
    string? UserName { get; }
    bool IsAuthenticated { get; }
}
```

`src/MSG.BlazorApp.Application/Interfaces/IEmailSender.cs`:
```csharp
namespace MSG.BlazorApp.Application.Interfaces;

public interface IEmailSender
{
    Task SendEmailAsync(string to, string subject, string body);
}
```

`src/MSG.BlazorApp.Application/Interfaces/IAuthService.cs`:
```csharp
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IAuthService
{
    Task<ServiceResult> LoginAsync(LoginRequest request);
    Task<ServiceResult> RegisterAsync(RegisterRequest request);
    Task<ServiceResult> ForgotPasswordAsync(ForgotPasswordRequest request);
    Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request);
    Task LogoutAsync();
}
```

`src/MSG.BlazorApp.Application/Interfaces/IUserService.cs`:
```csharp
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IUserService
{
    Task<ServiceResult<List<UserDto>>> GetAllUsersAsync();
    Task<ServiceResult<UserDto>> GetUserByIdAsync(string id);
    Task<ServiceResult> CreateUserAsync(CreateUserRequest request);
    Task<ServiceResult> UpdateUserAsync(UpdateUserRequest request);
    Task<ServiceResult> DeleteUserAsync(string id);
    Task<ServiceResult> ToggleActiveAsync(string id);
}
```

`src/MSG.BlazorApp.Application/Interfaces/IRoleService.cs`:
```csharp
using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IRoleService
{
    Task<ServiceResult<List<string>>> GetAllRoleNamesAsync();
}
```

- [ ] **Step 2: Create validators**

`src/MSG.BlazorApp.Application/Validators/LoginRequestValidator.cs`:
```csharp
using FluentValidation;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Application.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Invalid email format.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.");
    }
}
```

`src/MSG.BlazorApp.Application/Validators/RegisterRequestValidator.cs`:
```csharp
using FluentValidation;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Application.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("First name is required.")
            .MaximumLength(100);

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Last name is required.")
            .MaximumLength(100);

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Invalid email format.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");

        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password).WithMessage("Passwords do not match.");
    }
}
```

`src/MSG.BlazorApp.Application/Validators/ForgotPasswordRequestValidator.cs`:
```csharp
using FluentValidation;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Application.Validators;

public class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Invalid email format.");
    }
}
```

`src/MSG.BlazorApp.Application/Validators/ResetPasswordRequestValidator.cs`:
```csharp
using FluentValidation;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Application.Validators;

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");

        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.NewPassword).WithMessage("Passwords do not match.");
    }
}
```

`src/MSG.BlazorApp.Application/Validators/CreateUserRequestValidator.cs`:
```csharp
using FluentValidation;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");
        RuleFor(x => x.ConfirmPassword).Equal(x => x.Password).WithMessage("Passwords do not match.");
        RuleFor(x => x.Role).NotEmpty();
    }
}
```

`src/MSG.BlazorApp.Application/Validators/UpdateUserRequestValidator.cs`:
```csharp
using FluentValidation;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Role).NotEmpty();
    }
}
```

- [ ] **Step 3: Create ApplicationServiceExtensions**

`src/MSG.BlazorApp.Application/Extensions/ApplicationServiceExtensions.cs`:
```csharp
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace MSG.BlazorApp.Application.Extensions;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>();
        return services;
    }
}

public sealed class ApplicationAssemblyMarker { }
```

- [ ] **Step 4: Delete Class1.cs**

```powershell
Remove-Item src/MSG.BlazorApp.Application/Class1.cs
```

- [ ] **Step 5: Build**

```powershell
dotnet build src/MSG.BlazorApp.Application
```

Expected: `Build succeeded`.

- [ ] **Step 6: Commit**

```powershell
git add src/MSG.BlazorApp.Application/
git commit -m "feat(application): add service interfaces, validators, DI extensions"
```

---

### Task 5: Validator Unit Tests

**Files:**
- Create: `tests/MSG.BlazorApp.Tests/Validators/LoginRequestValidatorTests.cs`
- Create: `tests/MSG.BlazorApp.Tests/Validators/RegisterRequestValidatorTests.cs`
- Create: `tests/MSG.BlazorApp.Tests/Validators/CreateUserRequestValidatorTests.cs`

**Interfaces:**
- Consumes: All validators from Task 4

- [ ] **Step 1: Write LoginRequestValidator tests**

`tests/MSG.BlazorApp.Tests/Validators/LoginRequestValidatorTests.cs`:
```csharp
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Tests.Validators;

public class LoginRequestValidatorTests
{
    private readonly LoginRequestValidator _validator = new();

    [Fact]
    public void Should_HaveError_When_Email_IsEmpty()
    {
        var result = _validator.TestValidate(new LoginRequest { Email = "", Password = "Pass1word!" });
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void Should_HaveError_When_Email_IsInvalid()
    {
        var result = _validator.TestValidate(new LoginRequest { Email = "notanemail", Password = "Pass1word!" });
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void Should_HaveError_When_Password_IsEmpty()
    {
        var result = _validator.TestValidate(new LoginRequest { Email = "user@test.com", Password = "" });
        result.ShouldHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Should_NotHaveErrors_When_ValidRequest()
    {
        var result = _validator.TestValidate(new LoginRequest { Email = "user@test.com", Password = "Pass1word!" });
        result.ShouldNotHaveAnyValidationErrors();
    }
}
```

- [ ] **Step 2: Write RegisterRequestValidator tests**

`tests/MSG.BlazorApp.Tests/Validators/RegisterRequestValidatorTests.cs`:
```csharp
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Tests.Validators;

public class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    private static RegisterRequest ValidRequest() => new()
    {
        FirstName = "John",
        LastName = "Doe",
        Email = "john@test.com",
        Password = "SecurePass1",
        ConfirmPassword = "SecurePass1"
    };

    [Fact]
    public void Should_NotHaveErrors_When_ValidRequest()
    {
        _validator.TestValidate(ValidRequest()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_Password_TooShort()
    {
        var req = ValidRequest(); req.Password = "Ab1"; req.ConfirmPassword = "Ab1";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Should_HaveError_When_Password_NoUppercase()
    {
        var req = ValidRequest(); req.Password = "securepass1"; req.ConfirmPassword = "securepass1";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Should_HaveError_When_ConfirmPassword_Mismatch()
    {
        var req = ValidRequest(); req.ConfirmPassword = "Different1";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ConfirmPassword);
    }

    [Fact]
    public void Should_HaveError_When_Email_Invalid()
    {
        var req = ValidRequest(); req.Email = "bad-email";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Email);
    }
}
```

- [ ] **Step 3: Write CreateUserRequestValidator tests**

`tests/MSG.BlazorApp.Tests/Validators/CreateUserRequestValidatorTests.cs`:
```csharp
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Tests.Validators;

public class CreateUserRequestValidatorTests
{
    private readonly CreateUserRequestValidator _validator = new();

    private static CreateUserRequest ValidRequest() => new()
    {
        FirstName = "Jane",
        LastName = "Smith",
        Email = "jane@test.com",
        Password = "SecurePass1",
        ConfirmPassword = "SecurePass1",
        Role = "User"
    };

    [Fact]
    public void Should_NotHaveErrors_When_ValidRequest()
    {
        _validator.TestValidate(ValidRequest()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_FirstName_IsEmpty()
    {
        var req = ValidRequest(); req.FirstName = "";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.FirstName);
    }

    [Fact]
    public void Should_HaveError_When_Email_Invalid()
    {
        var req = ValidRequest(); req.Email = "not-valid";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void Should_HaveError_When_Passwords_Mismatch()
    {
        var req = ValidRequest(); req.ConfirmPassword = "Wrong1Pass";
        _validator.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ConfirmPassword);
    }
}
```

- [ ] **Step 4: Run tests**

```powershell
dotnet test tests/MSG.BlazorApp.Tests --filter "FullyQualifiedName~Validators"
```

Expected: All tests pass.

- [ ] **Step 5: Commit**

```powershell
git add tests/MSG.BlazorApp.Tests/
git commit -m "test(validators): add unit tests for Login, Register, CreateUser validators"
```

---

### Task 6: Infrastructure — AppDbContext & SeedDataService

**Files:**
- Delete: `src/MSG.BlazorApp.Infrastructure/Class1.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs`

**Interfaces:**
- Consumes: `ApplicationUser`, `ApplicationRole`, `IAuditableEntity`, `ICurrentUserService`
- Produces: `AppDbContext`, `SeedDataService` consumed by InfrastructureServiceExtensions

- [ ] **Step 1: Create AppDbContext**

`src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`:
```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Domain.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
{
    private readonly ICurrentUserService _currentUserService;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUserService currentUserService)
        : base(options)
    {
        _currentUserService = currentUserService;
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var userId = _currentUserService.UserId;

        foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = userId;
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = userId;
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = userId;
                    break;
            }
        }

        return await base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<ApplicationRole>().ToTable("Roles");
        builder.Entity<IdentityUserRole<string>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<string>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<string>>().ToTable("UserLogins");
        builder.Entity<IdentityUserToken<string>>().ToTable("UserTokens");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("RoleClaims");
    }
}
```

- [ ] **Step 2: Create SeedDataService**

`src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs`:
```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Persistence;

public class SeedDataService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SeedDataService> _logger;

    private static readonly string[] Roles = ["Admin", "Manager", "User"];

    public SeedDataService(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IConfiguration configuration,
        ILogger<SeedDataService> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        await SeedRolesAsync();
        await SeedAdminUserAsync();
    }

    private async Task SeedRolesAsync()
    {
        foreach (var roleName in Roles)
        {
            if (!await _roleManager.RoleExistsAsync(roleName))
            {
                var result = await _roleManager.CreateAsync(new ApplicationRole(roleName));
                if (result.Succeeded)
                    _logger.LogInformation("Created role {Role}", roleName);
                else
                    _logger.LogError("Failed to create role {Role}: {Errors}", roleName,
                        string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    private async Task SeedAdminUserAsync()
    {
        var email = _configuration["Seed:AdminEmail"] ?? "admin@msgapp.com";
        var password = _configuration["Seed:AdminPassword"] ?? "Admin@123456";

        if (await _userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "System",
            LastName = "Admin",
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "Admin");
            _logger.LogInformation("Seeded admin user {Email}", email);
        }
        else
        {
            _logger.LogError("Failed to seed admin user: {Errors}",
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }
}
```

- [ ] **Step 3: Delete Class1.cs**

```powershell
Remove-Item src/MSG.BlazorApp.Infrastructure/Class1.cs
```

- [ ] **Step 4: Build**

```powershell
dotnet build src/MSG.BlazorApp.Infrastructure
```

Expected: `Build succeeded`.

- [ ] **Step 5: Commit**

```powershell
git add src/MSG.BlazorApp.Infrastructure/
git commit -m "feat(infrastructure): add AppDbContext with audit trail and SeedDataService"
```

---

### Task 7: Infrastructure — Services & DI

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Services/CurrentUserService.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Services/EmailSenderStub.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Services/AuthService.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Services/UserService.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Services/RoleService.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`

**Interfaces:**
- Consumes: `ICurrentUserService`, `IEmailSender`, `IAuthService`, `IUserService`, `IRoleService`
- Produces: Concrete implementations + DI registration

- [ ] **Step 1: Create CurrentUserService**

`src/MSG.BlazorApp.Infrastructure/Services/CurrentUserService.cs`:
```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? UserId =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? UserName =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Name);

    public bool IsAuthenticated =>
        _httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;
}
```

- [ ] **Step 2: Create EmailSenderStub**

`src/MSG.BlazorApp.Infrastructure/Services/EmailSenderStub.cs`:
```csharp
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Services;

public class EmailSenderStub : IEmailSender
{
    private readonly ILogger<EmailSenderStub> _logger;

    public EmailSenderStub(ILogger<EmailSenderStub> logger)
    {
        _logger = logger;
    }

    public Task SendEmailAsync(string to, string subject, string body)
    {
        _logger.LogInformation("[EMAIL STUB] To: {To} | Subject: {Subject}", to, subject);
        return Task.CompletedTask;
    }
}
```

- [ ] **Step 3: Create AuthService**

`src/MSG.BlazorApp.Infrastructure/Services/AuthService.cs`:
```csharp
using Microsoft.AspNetCore.Identity;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailSender _emailSender;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailSender emailSender)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailSender = emailSender;
    }

    public async Task<ServiceResult> LoginAsync(LoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive)
            return ServiceResult.Fail("Invalid email or password.");

        var result = await _signInManager.PasswordSignInAsync(
            user, request.Password, request.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
            return ServiceResult.Ok();

        if (result.IsLockedOut)
            return ServiceResult.Fail("Account is locked. Try again later.");

        return ServiceResult.Fail("Invalid email or password.");
    }

    public async Task<ServiceResult> RegisterAsync(RegisterRequest request)
    {
        var existing = await _userManager.FindByEmailAsync(request.Email);
        if (existing is not null)
            return ServiceResult.Fail("Email already in use.");

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            FirstName = request.FirstName,
            LastName = request.LastName
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return ServiceResult.Fail("Registration failed.", result.Errors.Select(e => e.Description));

        await _userManager.AddToRoleAsync(user, "User");
        return ServiceResult.Ok("Registration successful.");
    }

    public async Task<ServiceResult> ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null)
            return ServiceResult.Ok("If an account exists, a reset link has been sent.");

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var resetLink = $"https://localhost/reset-password?email={Uri.EscapeDataString(request.Email)}&token={Uri.EscapeDataString(token)}";
        await _emailSender.SendEmailAsync(request.Email, "Reset your password", $"Click here: {resetLink}");

        return ServiceResult.Ok("If an account exists, a reset link has been sent.");
    }

    public async Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null)
            return ServiceResult.Fail("Invalid request.");

        var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
            return ServiceResult.Fail("Password reset failed.", result.Errors.Select(e => e.Description));

        return ServiceResult.Ok("Password reset successful.");
    }

    public async Task LogoutAsync() =>
        await _signInManager.SignOutAsync();
}
```

- [ ] **Step 4: Create UserService**

`src/MSG.BlazorApp.Infrastructure/Services/UserService.cs`:
```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class UserService : IUserService
{
    private readonly UserManager<ApplicationUser> _userManager;

    public UserService(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<ServiceResult<List<UserDto>>> GetAllUsersAsync()
    {
        var users = await _userManager.Users.ToListAsync();
        var dtos = new List<UserDto>();
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            dtos.Add(MapToDto(user, roles));
        }
        return ServiceResult<List<UserDto>>.Ok(dtos);
    }

    public async Task<ServiceResult<UserDto>> GetUserByIdAsync(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return ServiceResult<UserDto>.Fail("User not found.");

        var roles = await _userManager.GetRolesAsync(user);
        return ServiceResult<UserDto>.Ok(MapToDto(user, roles));
    }

    public async Task<ServiceResult> CreateUserAsync(CreateUserRequest request)
    {
        var existing = await _userManager.FindByEmailAsync(request.Email);
        if (existing is not null)
            return ServiceResult.Fail("Email already in use.");

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            FirstName = request.FirstName,
            LastName = request.LastName,
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return ServiceResult.Fail("Failed to create user.", result.Errors.Select(e => e.Description));

        await _userManager.AddToRoleAsync(user, request.Role);
        return ServiceResult.Ok("User created.");
    }

    public async Task<ServiceResult> UpdateUserAsync(UpdateUserRequest request)
    {
        var user = await _userManager.FindByIdAsync(request.Id);
        if (user is null)
            return ServiceResult.Fail("User not found.");

        user.FirstName = request.FirstName;
        user.LastName = request.LastName;
        user.Email = request.Email;
        user.UserName = request.Email;
        user.Address = request.Address;
        user.ZipCode = request.ZipCode;
        user.Country = request.Country;
        user.BirthDate = request.BirthDate;
        user.IsActive = request.IsActive;

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
            return ServiceResult.Fail("Failed to update user.", updateResult.Errors.Select(e => e.Description));

        var currentRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, request.Role);

        return ServiceResult.Ok("User updated.");
    }

    public async Task<ServiceResult> DeleteUserAsync(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return ServiceResult.Fail("User not found.");

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
            return ServiceResult.Fail("Failed to delete user.", result.Errors.Select(e => e.Description));

        return ServiceResult.Ok("User deleted.");
    }

    public async Task<ServiceResult> ToggleActiveAsync(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return ServiceResult.Fail("User not found.");

        user.IsActive = !user.IsActive;
        await _userManager.UpdateAsync(user);
        return ServiceResult.Ok(user.IsActive ? "User activated." : "User deactivated.");
    }

    private static UserDto MapToDto(ApplicationUser user, IList<string> roles) => new()
    {
        Id = user.Id,
        Email = user.Email ?? string.Empty,
        FirstName = user.FirstName,
        LastName = user.LastName,
        Avatar = user.Avatar,
        IsActive = user.IsActive,
        Roles = roles.ToList(),
        CreatedAt = user.CreatedAt
    };
}
```

- [ ] **Step 5: Create RoleService**

`src/MSG.BlazorApp.Infrastructure/Services/RoleService.cs`:
```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class RoleService : IRoleService
{
    private readonly RoleManager<ApplicationRole> _roleManager;

    public RoleService(RoleManager<ApplicationRole> roleManager)
    {
        _roleManager = roleManager;
    }

    public async Task<ServiceResult<List<string>>> GetAllRoleNamesAsync()
    {
        var roles = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
        return ServiceResult<List<string>>.Ok(roles);
    }
}
```

- [ ] **Step 6: Create InfrastructureServiceExtensions**

`src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`:
```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Infrastructure.Extensions;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.EnableRetryOnFailure();
            }));

        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequiredLength = 8;
            options.Password.RequireNonAlphanumeric = false;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.User.RequireUniqueEmail = true;
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders();

        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/login";
            options.LogoutPath = "/logout";
            options.AccessDeniedPath = "/access-denied";
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
        });

        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IEmailSender, EmailSenderStub>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<SeedDataService>();

        return services;
    }
}
```

- [ ] **Step 7: Build**

```powershell
dotnet build src/MSG.BlazorApp.Infrastructure
```

Expected: `Build succeeded`.

- [ ] **Step 8: Commit**

```powershell
git add src/MSG.BlazorApp.Infrastructure/
git commit -m "feat(infrastructure): add services, DI extensions, Identity configuration"
```

---

### Task 8: Service Unit Tests (AuthService + UserService)

**Files:**
- Create: `tests/MSG.BlazorApp.Tests/Helpers/MockHelpers.cs`
- Create: `tests/MSG.BlazorApp.Tests/Services/AuthServiceTests.cs`
- Create: `tests/MSG.BlazorApp.Tests/Services/UserServiceTests.cs`

**Interfaces:**
- Consumes: `AuthService`, `UserService` from Task 7; `ApplicationUser`, `ApplicationRole`

- [ ] **Step 1: Create MockHelpers**

`tests/MSG.BlazorApp.Tests/Helpers/MockHelpers.cs`:
```csharp
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Moq;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Tests.Helpers;

public static class MockHelpers
{
    public static Mock<UserManager<ApplicationUser>> CreateUserManagerMock()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new Mock<UserManager<ApplicationUser>>(
            store.Object, null, null, null, null, null, null, null, null);
    }

    public static Mock<SignInManager<ApplicationUser>> CreateSignInManagerMock(
        UserManager<ApplicationUser> userManager)
    {
        return new Mock<SignInManager<ApplicationUser>>(
            userManager,
            new Mock<IHttpContextAccessor>().Object,
            new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>().Object,
            null, null, null, null);
    }

    public static Mock<RoleManager<ApplicationRole>> CreateRoleManagerMock()
    {
        var store = new Mock<IRoleStore<ApplicationRole>>();
        return new Mock<RoleManager<ApplicationRole>>(store.Object, null, null, null, null);
    }
}
```

- [ ] **Step 2: Create AuthService tests**

`tests/MSG.BlazorApp.Tests/Services/AuthServiceTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Services;

public class AuthServiceTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly Mock<SignInManager<ApplicationUser>> _signInManagerMock;
    private readonly Mock<IEmailSender> _emailSenderMock;
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _userManagerMock = MockHelpers.CreateUserManagerMock();
        _signInManagerMock = MockHelpers.CreateSignInManagerMock(_userManagerMock.Object);
        _emailSenderMock = new Mock<IEmailSender>();
        _sut = new AuthService(_userManagerMock.Object, _signInManagerMock.Object, _emailSenderMock.Object);
    }

    [Fact]
    public async Task LoginAsync_Returns_Failure_When_User_NotFound()
    {
        _userManagerMock.Setup(x => x.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pw" });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Invalid email or password.");
    }

    [Fact]
    public async Task LoginAsync_Returns_Failure_When_User_Inactive()
    {
        var user = new ApplicationUser { IsActive = false, Email = "x@x.com" };
        _userManagerMock.Setup(x => x.FindByEmailAsync(It.IsAny<string>())).ReturnsAsync(user);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pw" });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task LoginAsync_Returns_Success_When_Credentials_Valid()
    {
        var user = new ApplicationUser { IsActive = true, Email = "x@x.com" };
        _userManagerMock.Setup(x => x.FindByEmailAsync(It.IsAny<string>())).ReturnsAsync(user);
        _signInManagerMock.Setup(x => x.PasswordSignInAsync(user, "ValidPass1", false, true))
            .ReturnsAsync(SignInResult.Success);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "ValidPass1" });

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task RegisterAsync_Returns_Failure_When_Email_Already_Used()
    {
        var existing = new ApplicationUser { Email = "taken@x.com" };
        _userManagerMock.Setup(x => x.FindByEmailAsync("taken@x.com")).ReturnsAsync(existing);

        var result = await _sut.RegisterAsync(new RegisterRequest
        {
            Email = "taken@x.com", FirstName = "A", LastName = "B",
            Password = "Pass1word", ConfirmPassword = "Pass1word"
        });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Email already in use.");
    }
}
```

- [ ] **Step 3: Create UserService tests**

`tests/MSG.BlazorApp.Tests/Services/UserServiceTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Moq;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Services;

public class UserServiceTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly UserService _sut;

    public UserServiceTests()
    {
        _userManagerMock = MockHelpers.CreateUserManagerMock();
        _sut = new UserService(_userManagerMock.Object);
    }

    [Fact]
    public async Task GetUserByIdAsync_Returns_Failure_When_NotFound()
    {
        _userManagerMock.Setup(x => x.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.GetUserByIdAsync("missing");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task DeleteUserAsync_Returns_Failure_When_NotFound()
    {
        _userManagerMock.Setup(x => x.FindByIdAsync("gone")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.DeleteUserAsync("gone");

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task ToggleActiveAsync_Deactivates_Active_User()
    {
        var user = new ApplicationUser { Id = "1", IsActive = true };
        _userManagerMock.Setup(x => x.FindByIdAsync("1")).ReturnsAsync(user);
        _userManagerMock.Setup(x => x.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ToggleActiveAsync("1");

        result.Success.Should().BeTrue();
        user.IsActive.Should().BeFalse();
    }
}
```

- [ ] **Step 4: Run tests**

```powershell
dotnet test tests/MSG.BlazorApp.Tests --filter "FullyQualifiedName~Services"
```

Expected: All tests pass.

- [ ] **Step 5: Commit**

```powershell
git add tests/MSG.BlazorApp.Tests/
git commit -m "test(services): add AuthService and UserService unit tests"
```

---

### Task 9: Web â€” Program.cs & appsettings.json

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Program.cs`
- Modify: `src/MSG.BlazorApp.Web/appsettings.json`
- Create: `src/MSG.BlazorApp.Web/appsettings.Development.json`

**Interfaces:**
- Consumes: `ApplicationServiceExtensions`, `InfrastructureServiceExtensions`
- Produces: runnable application entry point

- [ ] **Step 1: Replace Program.cs**

`src/MSG.BlazorApp.Web/Program.cs`:
```csharp
using MSG.BlazorApp.Application.Extensions;
using MSG.BlazorApp.Infrastructure.Extensions;
using MSG.BlazorApp.Infrastructure.Persistence;
using MudBlazor.Services;
using Serilog;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) =>
        configuration.ReadFrom.Configuration(context.Configuration)
                     .ReadFrom.Services(services)
                     .Enrich.FromLogContext());

    builder.Services.AddRazorComponents()
        .AddInteractiveServerComponents();

    builder.Services.AddCascadingAuthenticationState();
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddMudServices();

    builder.Services.AddApplicationServices();
    builder.Services.AddInfrastructureServices(builder.Configuration);

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        var seeder = scope.ServiceProvider.GetRequiredService<SeedDataService>();
        await seeder.SeedAsync();
    }

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    app.UseStaticFiles();
    app.UseAntiforgery();
    app.UseSerilogRequestLogging();

    app.MapRazorComponents<MSG.BlazorApp.Web.Components.App>()
        .AddInteractiveServerRenderMode();

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
```

- [ ] **Step 2: Replace appsettings.json**

`src/MSG.BlazorApp.Web/appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=MsgBlazorDb;Username=postgres;Password=yourpassword"
  },
  "Seed": {
    "AdminEmail": "admin@msgapp.com",
    "AdminPassword": "Admin@123456"
  },
  "Serilog": {
    "Using": [ "Serilog.Sinks.Console", "Serilog.Sinks.File" ],
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning",
        "Microsoft.Hosting.Lifetime": "Information"
      }
    },
    "WriteTo": [
      { "Name": "Console" },
      {
        "Name": "File",
        "Args": {
          "path": "Logs/log-.txt",
          "rollingInterval": "Day",
          "retainedFileCountLimit": 30
        }
      }
    ],
    "Enrich": [ "FromLogContext", "WithMachineName" ]
  },
  "AllowedHosts": "*"
}
```

`src/MSG.BlazorApp.Web/appsettings.Development.json`:
```json
{
  "Serilog": {
    "MinimumLevel": {
      "Default": "Debug",
      "Override": {
        "Microsoft": "Information",
        "Microsoft.EntityFrameworkCore.Database.Command": "Information"
      }
    }
  }
}
```

- [ ] **Step 3: Build Web**

```powershell
dotnet build src/MSG.BlazorApp.Web
```

Expected: `Build succeeded`.

- [ ] **Step 4: Commit**

```powershell
git add src/MSG.BlazorApp.Web/Program.cs src/MSG.BlazorApp.Web/appsettings*.json
git commit -m "feat(web): configure Program.cs, Serilog, seed, MudBlazor"
```

---

### Task 10: Web â€” App.razor, Routes.razor, Layouts & Shared Components

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/App.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Routes.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Layout/AdminLayout.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Layout/AuthLayout.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Shared/RedirectToLogin.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/_Imports.razor`

- [ ] **Step 1: Replace App.razor**

`src/MSG.BlazorApp.Web/Components/App.razor`:
```razor
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <base href="/" />
    <link href="app.css" rel="stylesheet" />
    <link href="MSG.BlazorApp.Web.styles.css" rel="stylesheet" />
    <HeadOutlet />
</head>
<body>
    <Routes />
    <script src="_framework/blazor.web.js"></script>
</body>
</html>
```

- [ ] **Step 2: Create Routes.razor**

`src/MSG.BlazorApp.Web/Components/Routes.razor`:
```razor
<Router AppAssembly="typeof(App).Assembly">
    <Found Context="routeData">
        <AuthorizeRouteView RouteData="routeData" DefaultLayout="typeof(AdminLayout)">
            <NotAuthorized>
                <RedirectToLogin />
            </NotAuthorized>
            <Authorizing>
                <MudProgressCircular Indeterminate="true" Color="Color.Primary" />
            </Authorizing>
        </AuthorizeRouteView>
        <FocusOnNavigate RouteData="routeData" Selector="h1" />
    </Found>
    <NotFound>
        <PageTitle>Not found</PageTitle>
        <LayoutView Layout="typeof(AdminLayout)">
            <MudText Typo="Typo.h4">Page not found.</MudText>
        </LayoutView>
    </NotFound>
</Router>
```

- [ ] **Step 3: Create AdminLayout**

`src/MSG.BlazorApp.Web/Components/Layout/AdminLayout.razor`:
```razor
@inherits LayoutComponentBase

<MudThemeProvider />
<MudPopoverProvider />
<MudDialogProvider />
<MudSnackbarProvider />

<MudLayout>
    <MudAppBar Elevation="1" Color="Color.Primary">
        <MudIconButton Icon="@Icons.Material.Filled.Menu"
                       Color="Color.Inherit"
                       Edge="Edge.Start"
                       OnClick="DrawerToggle" />
        <MudText Typo="Typo.h6" Class="ml-3">MSG Admin</MudText>
        <MudSpacer />
        <UserAvatar />
    </MudAppBar>

    <MudDrawer @bind-Open="_drawerOpen"
               Variant="DrawerVariant.Responsive"
               Elevation="2"
               ClipMode="DrawerClipMode.Always">
        <MudDrawerHeader>
            <MudText Typo="Typo.subtitle1" Class="mt-1">Navigation</MudText>
        </MudDrawerHeader>
        <NavMenu />
    </MudDrawer>

    <MudMainContent>
        <MudContainer MaxWidth="MaxWidth.ExtraLarge" Class="mt-4 mb-4">
            @Body
        </MudContainer>
    </MudMainContent>
</MudLayout>

@code {
    private bool _drawerOpen = true;
    private void DrawerToggle() => _drawerOpen = !_drawerOpen;
}
```

- [ ] **Step 4: Create AuthLayout**

`src/MSG.BlazorApp.Web/Components/Layout/AuthLayout.razor`:
```razor
@inherits LayoutComponentBase

<MudThemeProvider />
<MudPopoverProvider />
<MudDialogProvider />
<MudSnackbarProvider />

<MudLayout>
    <MudMainContent>
        <MudContainer MaxWidth="MaxWidth.Small"
                      Class="d-flex flex-column align-center justify-center"
                      Style="min-height: 100vh;">
            @Body
        </MudContainer>
    </MudMainContent>
</MudLayout>
```

- [ ] **Step 5: Create NavMenu**

`src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`:
```razor
<MudNavMenu>
    <MudNavLink Href="/dashboard" Icon="@Icons.Material.Filled.Dashboard" Match="NavLinkMatch.Prefix">
        Dashboard
    </MudNavLink>
    <MudNavLink Href="/users" Icon="@Icons.Material.Filled.People" Match="NavLinkMatch.Prefix">
        Users
    </MudNavLink>
</MudNavMenu>
```

- [ ] **Step 6: Create RedirectToLogin**

`src/MSG.BlazorApp.Web/Components/Shared/RedirectToLogin.razor`:
```razor
@inject NavigationManager Navigation

@code {
    protected override void OnInitialized()
    {
        Navigation.NavigateTo($"/login?returnUrl={Uri.EscapeDataString(Navigation.Uri)}", forceLoad: false);
    }
}
```

- [ ] **Step 7: Create UserAvatar**

`src/MSG.BlazorApp.Web/Components/Shared/UserAvatar.razor`:
```razor
@inject AuthenticationStateProvider AuthStateProvider
@inject NavigationManager Navigation

<MudMenu AnchorOrigin="Origin.BottomRight" TransformOrigin="Origin.TopRight">
    <ActivatorContent>
        <MudAvatar Color="Color.Secondary" Size="Size.Small" Class="cursor-pointer">
            @(_userName?.Substring(0, 1).ToUpper() ?? "?")
        </MudAvatar>
    </ActivatorContent>
    <ChildContent>
        <MudMenuItem Icon="@Icons.Material.Filled.Person">@_userName</MudMenuItem>
        <MudDivider />
        <MudMenuItem Icon="@Icons.Material.Filled.Logout" OnClick="Logout">Logout</MudMenuItem>
    </ChildContent>
</MudMenu>

@code {
    private string? _userName;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthStateProvider.GetAuthenticationStateAsync();
        _userName = auth.User.Identity?.Name;
    }

    private void Logout() => Navigation.NavigateTo("/logout", forceLoad: true);
}
```

- [ ] **Step 8: Update _Imports.razor**

`src/MSG.BlazorApp.Web/Components/_Imports.razor`:
```razor
@using System.Net.Http
@using System.Net.Http.Json
@using Microsoft.AspNetCore.Components.Authorization
@using Microsoft.AspNetCore.Components.Forms
@using Microsoft.AspNetCore.Components.Routing
@using Microsoft.AspNetCore.Components.Web
@using Microsoft.AspNetCore.Components.Web.Virtualization
@using Microsoft.JSInterop
@using MudBlazor
@using Blazored.FluentValidation
@using MSG.BlazorApp.Web.Components
@using MSG.BlazorApp.Web.Components.Layout
@using MSG.BlazorApp.Web.Components.Shared
@using MSG.BlazorApp.Application.Interfaces
@using MSG.BlazorApp.Contracts.Auth
@using MSG.BlazorApp.Contracts.Users
@using MSG.BlazorApp.Contracts.Common
```

- [ ] **Step 9: Build**

```powershell
dotnet build src/MSG.BlazorApp.Web
```

Expected: `Build succeeded`.

- [ ] **Step 10: Commit**

```powershell
git add src/MSG.BlazorApp.Web/Components/
git commit -m "feat(web): add App.razor, Routes.razor, AdminLayout, AuthLayout, NavMenu, shared components"
```

---

### Task 11: Web â€” Auth Pages

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Auth/Login.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Auth/Register.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Auth/ForgotPassword.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Auth/ResetPassword.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Auth/Logout.razor`

All auth pages use `@rendermode InteractiveServer` and `@layout AuthLayout`.

- [ ] **Step 1: Create Login page**

`src/MSG.BlazorApp.Web/Components/Pages/Auth/Login.razor`:
```razor
@page "/login"
@rendermode InteractiveServer
@layout AuthLayout
@inject IAuthService AuthService
@inject NavigationManager Navigation
@inject ISnackbar Snackbar

<PageTitle>Login</PageTitle>

<MudPaper Class="pa-8 ma-4" Elevation="3" Style="min-width: 360px;">
    <MudText Typo="Typo.h5" Class="mb-4" Align="Align.Center">Sign In</MudText>

    <EditForm Model="_model" OnValidSubmit="HandleLogin">
        <FluentValidationValidator />

        <MudTextField @bind-Value="_model.Email"
                      Label="Email"
                      InputType="InputType.Email"
                      Variant="Variant.Outlined"
                      Class="mb-3"
                      For="@(() => _model.Email)" />

        <MudTextField @bind-Value="_model.Password"
                      Label="Password"
                      InputType="@(_showPassword ? InputType.Text : InputType.Password)"
                      Variant="Variant.Outlined"
                      Class="mb-3"
                      Adornment="Adornment.End"
                      AdornmentIcon="@(_showPassword ? Icons.Material.Filled.Visibility : Icons.Material.Filled.VisibilityOff)"
                      OnAdornmentClick="@(() => _showPassword = !_showPassword)"
                      For="@(() => _model.Password)" />

        <MudCheckBox @bind-Value="_model.RememberMe" Label="Remember me" Class="mb-3" />

        <MudButton ButtonType="ButtonType.Submit"
                   Variant="Variant.Filled"
                   Color="Color.Primary"
                   FullWidth="true"
                   Disabled="_loading">
            @(_loading ? "Signing in..." : "Sign In")
        </MudButton>
    </EditForm>

    <MudDivider Class="my-4" />
    <MudLink Href="/forgot-password">Forgot your password?</MudLink>
</MudPaper>

@code {
    private readonly LoginRequest _model = new();
    private bool _loading;
    private bool _showPassword;

    [SupplyParameterFromQuery]
    private string? ReturnUrl { get; set; }

    private async Task HandleLogin()
    {
        _loading = true;
        var result = await AuthService.LoginAsync(_model);
        _loading = false;

        if (result.Success)
            Navigation.NavigateTo(ReturnUrl ?? "/dashboard", forceLoad: true);
        else
            Snackbar.Add(result.Message ?? "Login failed.", Severity.Error);
    }
}
```

- [ ] **Step 2: Create Register page**

`src/MSG.BlazorApp.Web/Components/Pages/Auth/Register.razor`:
```razor
@page "/register"
@rendermode InteractiveServer
@layout AuthLayout
@inject IAuthService AuthService
@inject NavigationManager Navigation
@inject ISnackbar Snackbar

<PageTitle>Register</PageTitle>

<MudPaper Class="pa-8 ma-4" Elevation="3" Style="min-width: 380px;">
    <MudText Typo="Typo.h5" Class="mb-4" Align="Align.Center">Create Account</MudText>

    <EditForm Model="_model" OnValidSubmit="HandleRegister">
        <FluentValidationValidator />

        <MudGrid>
            <MudItem xs="6">
                <MudTextField @bind-Value="_model.FirstName" Label="First Name"
                              Variant="Variant.Outlined" For="@(() => _model.FirstName)" />
            </MudItem>
            <MudItem xs="6">
                <MudTextField @bind-Value="_model.LastName" Label="Last Name"
                              Variant="Variant.Outlined" For="@(() => _model.LastName)" />
            </MudItem>
        </MudGrid>

        <MudTextField @bind-Value="_model.Email" Label="Email" InputType="InputType.Email"
                      Variant="Variant.Outlined" Class="mt-3" For="@(() => _model.Email)" />

        <MudTextField @bind-Value="_model.Password" Label="Password"
                      InputType="InputType.Password" Variant="Variant.Outlined"
                      Class="mt-3" For="@(() => _model.Password)" />

        <MudTextField @bind-Value="_model.ConfirmPassword" Label="Confirm Password"
                      InputType="InputType.Password" Variant="Variant.Outlined"
                      Class="mt-3" For="@(() => _model.ConfirmPassword)" />

        <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                   Color="Color.Primary" FullWidth="true" Class="mt-4" Disabled="_loading">
            @(_loading ? "Creating..." : "Create Account")
        </MudButton>
    </EditForm>

    <MudDivider Class="my-4" />
    <MudLink Href="/login">Already have an account? Sign in</MudLink>
</MudPaper>

@code {
    private readonly RegisterRequest _model = new();
    private bool _loading;

    private async Task HandleRegister()
    {
        _loading = true;
        var result = await AuthService.RegisterAsync(_model);
        _loading = false;

        if (result.Success)
        {
            Snackbar.Add(result.Message ?? "Registered!", Severity.Success);
            Navigation.NavigateTo("/login");
        }
        else
        {
            foreach (var error in result.Errors)
                Snackbar.Add(error, Severity.Error);
            if (!result.Errors.Any())
                Snackbar.Add(result.Message ?? "Registration failed.", Severity.Error);
        }
    }
}
```

- [ ] **Step 3: Create ForgotPassword page**

`src/MSG.BlazorApp.Web/Components/Pages/Auth/ForgotPassword.razor`:
```razor
@page "/forgot-password"
@rendermode InteractiveServer
@layout AuthLayout
@inject IAuthService AuthService
@inject ISnackbar Snackbar

<PageTitle>Forgot Password</PageTitle>

<MudPaper Class="pa-8 ma-4" Elevation="3" Style="min-width: 360px;">
    <MudText Typo="Typo.h5" Class="mb-2" Align="Align.Center">Reset Password</MudText>
    <MudText Typo="Typo.body2" Class="mb-4" Align="Align.Center">
        Enter your email and we will send a reset link.
    </MudText>

    @if (!_submitted)
    {
        <EditForm Model="_model" OnValidSubmit="HandleSubmit">
            <FluentValidationValidator />
            <MudTextField @bind-Value="_model.Email" Label="Email" InputType="InputType.Email"
                          Variant="Variant.Outlined" Class="mb-4" For="@(() => _model.Email)" />
            <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                       Color="Color.Primary" FullWidth="true" Disabled="_loading">
                @(_loading ? "Sending..." : "Send Reset Link")
            </MudButton>
        </EditForm>
    }
    else
    {
        <MudAlert Severity="Severity.Success">
            If an account with that email exists, a reset link has been sent.
        </MudAlert>
    }

    <MudDivider Class="my-4" />
    <MudLink Href="/login">Back to Sign In</MudLink>
</MudPaper>

@code {
    private readonly ForgotPasswordRequest _model = new();
    private bool _loading;
    private bool _submitted;

    private async Task HandleSubmit()
    {
        _loading = true;
        await AuthService.ForgotPasswordAsync(_model);
        _loading = false;
        _submitted = true;
    }
}
```

- [ ] **Step 4: Create ResetPassword page**

`src/MSG.BlazorApp.Web/Components/Pages/Auth/ResetPassword.razor`:
```razor
@page "/reset-password"
@rendermode InteractiveServer
@layout AuthLayout
@inject IAuthService AuthService
@inject NavigationManager Navigation
@inject ISnackbar Snackbar

<PageTitle>Set New Password</PageTitle>

<MudPaper Class="pa-8 ma-4" Elevation="3" Style="min-width: 360px;">
    <MudText Typo="Typo.h5" Class="mb-4" Align="Align.Center">Set New Password</MudText>

    <EditForm Model="_model" OnValidSubmit="HandleReset">
        <FluentValidationValidator />
        <MudTextField @bind-Value="_model.NewPassword" Label="New Password"
                      InputType="InputType.Password" Variant="Variant.Outlined"
                      Class="mb-3" For="@(() => _model.NewPassword)" />
        <MudTextField @bind-Value="_model.ConfirmPassword" Label="Confirm Password"
                      InputType="InputType.Password" Variant="Variant.Outlined"
                      Class="mb-4" For="@(() => _model.ConfirmPassword)" />
        <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                   Color="Color.Primary" FullWidth="true" Disabled="_loading">
            @(_loading ? "Resetting..." : "Reset Password")
        </MudButton>
    </EditForm>
</MudPaper>

@code {
    private readonly ResetPasswordRequest _model = new();
    private bool _loading;

    [SupplyParameterFromQuery] private string? Email { get; set; }
    [SupplyParameterFromQuery] private string? Token { get; set; }

    protected override void OnParametersSet()
    {
        _model.Email = Email ?? string.Empty;
        _model.Token = Token ?? string.Empty;
    }

    private async Task HandleReset()
    {
        _loading = true;
        var result = await AuthService.ResetPasswordAsync(_model);
        _loading = false;

        if (result.Success)
        {
            Snackbar.Add("Password reset successfully.", Severity.Success);
            Navigation.NavigateTo("/login");
        }
        else
            Snackbar.Add(result.Message ?? "Reset failed.", Severity.Error);
    }
}
```

- [ ] **Step 5: Create Logout**

`src/MSG.BlazorApp.Web/Components/Pages/Auth/Logout.razor`:
```razor
@page "/logout"
@inject IAuthService AuthService
@inject NavigationManager Navigation

@code {
    protected override async Task OnInitializedAsync()
    {
        await AuthService.LogoutAsync();
        Navigation.NavigateTo("/login", forceLoad: true);
    }
}
```

- [ ] **Step 6: Build**

```powershell
dotnet build src/MSG.BlazorApp.Web
```

Expected: `Build succeeded`.

- [ ] **Step 7: Commit**

```powershell
git add src/MSG.BlazorApp.Web/Components/Pages/Auth/
git commit -m "feat(web): add Login, Register, ForgotPassword, ResetPassword, Logout pages"
```

---

### Task 12: Web â€” Admin Pages (Dashboard + Users CRUD)

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Dashboard.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserList.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserCreateDialog.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserEditDialog.razor`

All admin pages use `@rendermode InteractiveServer` and `@attribute [Authorize]`.

- [ ] **Step 1: Create Dashboard**

`src/MSG.BlazorApp.Web/Components/Pages/Admin/Dashboard.razor`:
```razor
@page "/dashboard"
@rendermode InteractiveServer
@attribute [Authorize]
@inject IUserService UserService

<PageTitle>Dashboard</PageTitle>

<MudText Typo="Typo.h4" Class="mb-4">Dashboard</MudText>

<MudGrid>
    <MudItem xs="12" sm="6" md="3">
        <MudPaper Class="pa-4" Elevation="2">
            <MudText Typo="Typo.subtitle2" Color="Color.Secondary">Total Users</MudText>
            <MudText Typo="Typo.h4">@_totalUsers</MudText>
        </MudPaper>
    </MudItem>
    <MudItem xs="12" sm="6" md="3">
        <MudPaper Class="pa-4" Elevation="2">
            <MudText Typo="Typo.subtitle2" Color="Color.Secondary">Active Users</MudText>
            <MudText Typo="Typo.h4">@_activeUsers</MudText>
        </MudPaper>
    </MudItem>
    <MudItem xs="12" sm="6" md="3">
        <MudPaper Class="pa-4" Elevation="2">
            <MudText Typo="Typo.subtitle2" Color="Color.Secondary">Admins</MudText>
            <MudText Typo="Typo.h4">@_adminCount</MudText>
        </MudPaper>
    </MudItem>
    <MudItem xs="12" sm="6" md="3">
        <MudPaper Class="pa-4" Elevation="2">
            <MudText Typo="Typo.subtitle2" Color="Color.Secondary">Inactive</MudText>
            <MudText Typo="Typo.h4">@_inactiveUsers</MudText>
        </MudPaper>
    </MudItem>
</MudGrid>

@code {
    private int _totalUsers;
    private int _activeUsers;
    private int _adminCount;
    private int _inactiveUsers;

    protected override async Task OnInitializedAsync()
    {
        var result = await UserService.GetAllUsersAsync();
        if (result.Success && result.Data is not null)
        {
            _totalUsers = result.Data.Count;
            _activeUsers = result.Data.Count(u => u.IsActive);
            _inactiveUsers = result.Data.Count(u => !u.IsActive);
            _adminCount = result.Data.Count(u => u.Roles.Contains("Admin"));
        }
    }
}
```

- [ ] **Step 2: Create UserList page**

`src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserList.razor`:
```razor
@page "/users"
@rendermode InteractiveServer
@attribute [Authorize(Roles = "Admin,Manager")]
@inject IUserService UserService
@inject IDialogService DialogService
@inject ISnackbar Snackbar

<PageTitle>Users</PageTitle>

<MudText Typo="Typo.h4" Class="mb-4">Users</MudText>

<MudPaper Elevation="2" Class="pa-4">
    <MudToolBar DisableGutters="true" Class="mb-3">
        <MudTextField @bind-Value="_searchString"
                      Placeholder="Search by name or email..."
                      Adornment="Adornment.Start"
                      AdornmentIcon="@Icons.Material.Filled.Search"
                      Immediate="true"
                      Variant="Variant.Outlined"
                      Margin="Margin.Dense"
                      Style="max-width:320px" />
        <MudSpacer />
        <MudButton Variant="Variant.Filled" Color="Color.Primary"
                   StartIcon="@Icons.Material.Filled.Add"
                   OnClick="OpenCreateDialog">
            New User
        </MudButton>
    </MudToolBar>

    <MudTable Items="_users" Filter="FilterFunc" Dense="true" Hover="true" Loading="_loading">
        <HeaderContent>
            <MudTh>Name</MudTh>
            <MudTh>Email</MudTh>
            <MudTh>Role</MudTh>
            <MudTh>Status</MudTh>
            <MudTh>Actions</MudTh>
        </HeaderContent>
        <RowTemplate>
            <MudTd>
                <MudAvatar Size="Size.Small" Class="mr-2" Color="Color.Primary">
                    @(context.FullName.Length > 0 ? context.FullName.Substring(0, 1).ToUpper() : "?")
                </MudAvatar>
                @context.FullName
            </MudTd>
            <MudTd>@context.Email</MudTd>
            <MudTd>@string.Join(", ", context.Roles)</MudTd>
            <MudTd>
                <MudChip Size="Size.Small"
                         Color="@(context.IsActive ? Color.Success : Color.Error)">
                    @(context.IsActive ? "Active" : "Inactive")
                </MudChip>
            </MudTd>
            <MudTd>
                <MudIconButton Icon="@Icons.Material.Filled.Edit" Size="Size.Small"
                               OnClick="@(() => OpenEditDialog(context))" />
                <MudIconButton Icon="@(context.IsActive ? Icons.Material.Filled.Block : Icons.Material.Filled.CheckCircle)"
                               Size="Size.Small"
                               OnClick="@(() => ToggleActive(context))" />
                <MudIconButton Icon="@Icons.Material.Filled.Delete" Size="Size.Small"
                               Color="Color.Error"
                               OnClick="@(() => DeleteUser(context))" />
            </MudTd>
        </RowTemplate>
    </MudTable>
</MudPaper>

@code {
    private List<UserDto> _users = [];
    private string _searchString = string.Empty;
    private bool _loading = true;

    protected override async Task OnInitializedAsync() => await LoadUsers();

    private async Task LoadUsers()
    {
        _loading = true;
        var result = await UserService.GetAllUsersAsync();
        _users = result.Data ?? [];
        _loading = false;
    }

    private bool FilterFunc(UserDto user) =>
        string.IsNullOrWhiteSpace(_searchString) ||
        user.FullName.Contains(_searchString, StringComparison.OrdinalIgnoreCase) ||
        user.Email.Contains(_searchString, StringComparison.OrdinalIgnoreCase);

    private async Task OpenCreateDialog()
    {
        var dialog = await DialogService.ShowAsync<UserCreateDialog>("Create User");
        var result = await dialog.Result;
        if (result is { Canceled: false }) await LoadUsers();
    }

    private async Task OpenEditDialog(UserDto user)
    {
        var parameters = new DialogParameters<UserEditDialog> { { x => x.UserId, user.Id } };
        var dialog = await DialogService.ShowAsync<UserEditDialog>("Edit User", parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false }) await LoadUsers();
    }

    private async Task ToggleActive(UserDto user)
    {
        var result = await UserService.ToggleActiveAsync(user.Id);
        if (result.Success)
        {
            Snackbar.Add(result.Message, Severity.Success);
            await LoadUsers();
        }
        else
            Snackbar.Add(result.Message ?? "Failed.", Severity.Error);
    }

    private async Task DeleteUser(UserDto user)
    {
        var confirmed = await DialogService.ShowMessageBox(
            "Confirm Delete",
            $"Delete user {user.FullName}? This cannot be undone.",
            yesText: "Delete", cancelText: "Cancel");

        if (confirmed == true)
        {
            var result = await UserService.DeleteUserAsync(user.Id);
            if (result.Success)
            {
                Snackbar.Add(result.Message, Severity.Success);
                await LoadUsers();
            }
            else
                Snackbar.Add(result.Message ?? "Failed.", Severity.Error);
        }
    }
}
```

- [ ] **Step 3: Create UserCreateDialog**

`src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserCreateDialog.razor`:
```razor
@inject IUserService UserService
@inject IRoleService RoleService
@inject ISnackbar Snackbar

<MudDialog>
    <TitleContent>Create New User</TitleContent>
    <DialogContent>
        <EditForm Model="_model" OnValidSubmit="HandleCreate">
            <FluentValidationValidator />
            <MudGrid>
                <MudItem xs="6">
                    <MudTextField @bind-Value="_model.FirstName" Label="First Name"
                                  Variant="Variant.Outlined" For="@(() => _model.FirstName)" />
                </MudItem>
                <MudItem xs="6">
                    <MudTextField @bind-Value="_model.LastName" Label="Last Name"
                                  Variant="Variant.Outlined" For="@(() => _model.LastName)" />
                </MudItem>
                <MudItem xs="12">
                    <MudTextField @bind-Value="_model.Email" Label="Email"
                                  InputType="InputType.Email" Variant="Variant.Outlined"
                                  For="@(() => _model.Email)" />
                </MudItem>
                <MudItem xs="6">
                    <MudTextField @bind-Value="_model.Password" Label="Password"
                                  InputType="InputType.Password" Variant="Variant.Outlined"
                                  For="@(() => _model.Password)" />
                </MudItem>
                <MudItem xs="6">
                    <MudTextField @bind-Value="_model.ConfirmPassword" Label="Confirm Password"
                                  InputType="InputType.Password" Variant="Variant.Outlined"
                                  For="@(() => _model.ConfirmPassword)" />
                </MudItem>
                <MudItem xs="12">
                    <MudSelect @bind-Value="_model.Role" Label="Role" Variant="Variant.Outlined">
                        @foreach (var role in _roles)
                        {
                            <MudSelectItem Value="@role">@role</MudSelectItem>
                        }
                    </MudSelect>
                </MudItem>
            </MudGrid>
            <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                       Color="Color.Primary" Class="mt-3" Disabled="_loading">
                @(_loading ? "Creating..." : "Create User")
            </MudButton>
        </EditForm>
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">Cancel</MudButton>
    </DialogActions>
</MudDialog>

@code {
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    private readonly CreateUserRequest _model = new();
    private List<string> _roles = [];
    private bool _loading;

    protected override async Task OnInitializedAsync()
    {
        var result = await RoleService.GetAllRoleNamesAsync();
        _roles = result.Data ?? ["Admin", "Manager", "User"];
    }

    private async Task HandleCreate()
    {
        _loading = true;
        var result = await UserService.CreateUserAsync(_model);
        _loading = false;

        if (result.Success)
        {
            Snackbar.Add(result.Message ?? "User created.", Severity.Success);
            MudDialog.Close(DialogResult.Ok(true));
        }
        else
        {
            foreach (var error in result.Errors)
                Snackbar.Add(error, Severity.Error);
            if (!result.Errors.Any())
                Snackbar.Add(result.Message ?? "Failed.", Severity.Error);
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
```

- [ ] **Step 4: Create UserEditDialog**

`src/MSG.BlazorApp.Web/Components/Pages/Admin/Users/UserEditDialog.razor`:
```razor
@inject IUserService UserService
@inject IRoleService RoleService
@inject ISnackbar Snackbar

<MudDialog>
    <TitleContent>Edit User</TitleContent>
    <DialogContent>
        @if (_loading)
        {
            <MudProgressCircular Indeterminate="true" />
        }
        else
        {
            <EditForm Model="_model" OnValidSubmit="HandleUpdate">
                <FluentValidationValidator />
                <MudGrid>
                    <MudItem xs="6">
                        <MudTextField @bind-Value="_model.FirstName" Label="First Name"
                                      Variant="Variant.Outlined" For="@(() => _model.FirstName)" />
                    </MudItem>
                    <MudItem xs="6">
                        <MudTextField @bind-Value="_model.LastName" Label="Last Name"
                                      Variant="Variant.Outlined" For="@(() => _model.LastName)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_model.Email" Label="Email"
                                      InputType="InputType.Email" Variant="Variant.Outlined"
                                      For="@(() => _model.Email)" />
                    </MudItem>
                    <MudItem xs="6">
                        <MudTextField @bind-Value="_model.Address" Label="Address"
                                      Variant="Variant.Outlined" />
                    </MudItem>
                    <MudItem xs="3">
                        <MudTextField @bind-Value="_model.ZipCode" Label="Zip Code"
                                      Variant="Variant.Outlined" />
                    </MudItem>
                    <MudItem xs="3">
                        <MudTextField @bind-Value="_model.Country" Label="Country"
                                      Variant="Variant.Outlined" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudSelect @bind-Value="_model.Role" Label="Role" Variant="Variant.Outlined">
                            @foreach (var role in _roles)
                            {
                                <MudSelectItem Value="@role">@role</MudSelectItem>
                            }
                        </MudSelect>
                    </MudItem>
                    <MudItem xs="12">
                        <MudCheckBox @bind-Value="_model.IsActive" Label="Active" />
                    </MudItem>
                </MudGrid>
                <MudButton ButtonType="ButtonType.Submit" Variant="Variant.Filled"
                           Color="Color.Primary" Class="mt-3" Disabled="_saving">
                    @(_saving ? "Saving..." : "Save Changes")
                </MudButton>
            </EditForm>
        }
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">Cancel</MudButton>
    </DialogActions>
</MudDialog>

@code {
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public string UserId { get; set; } = string.Empty;

    private readonly UpdateUserRequest _model = new();
    private List<string> _roles = [];
    private bool _loading = true;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        var rolesResult = await RoleService.GetAllRoleNamesAsync();
        _roles = rolesResult.Data ?? ["Admin", "Manager", "User"];

        var userResult = await UserService.GetUserByIdAsync(UserId);
        if (userResult.Success && userResult.Data is not null)
        {
            var user = userResult.Data;
            _model.Id = user.Id;
            _model.FirstName = user.FirstName ?? string.Empty;
            _model.LastName = user.LastName ?? string.Empty;
            _model.Email = user.Email;
            _model.IsActive = user.IsActive;
            _model.Role = user.Roles.FirstOrDefault() ?? "User";
        }
        _loading = false;
    }

    private async Task HandleUpdate()
    {
        _saving = true;
        var result = await UserService.UpdateUserAsync(_model);
        _saving = false;

        if (result.Success)
        {
            Snackbar.Add(result.Message ?? "User updated.", Severity.Success);
            MudDialog.Close(DialogResult.Ok(true));
        }
        else
            Snackbar.Add(result.Message ?? "Failed.", Severity.Error);
    }

    private void Cancel() => MudDialog.Cancel();
}
```

- [ ] **Step 5: Build**

```powershell
dotnet build src/MSG.BlazorApp.Web
```

Expected: `Build succeeded`.

- [ ] **Step 6: Commit**

```powershell
git add src/MSG.BlazorApp.Web/Components/Pages/
git commit -m "feat(web): add Dashboard and Users CRUD pages with MudBlazor dialogs"
```

---

### Task 13: EF Core Migration & Verification

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Migrations/` (auto-generated by EF)

Prerequisites: PostgreSQL running locally; connection string correct in appsettings.json.

- [ ] **Step 1: Install EF Core tools (if not already installed)**

```powershell
dotnet tool install --global dotnet-ef
```

If already installed:
```powershell
dotnet tool update --global dotnet-ef
```

- [ ] **Step 2: Add design-time package to Infrastructure**

```powershell
dotnet add src/MSG.BlazorApp.Infrastructure package Microsoft.EntityFrameworkCore.Design
```

- [ ] **Step 3: Create initial migration**

```powershell
dotnet ef migrations add InitialCreate `
  --project src/MSG.BlazorApp.Infrastructure `
  --startup-project src/MSG.BlazorApp.Web `
  --output-dir Migrations
```

Expected: Migration files created in `src/MSG.BlazorApp.Infrastructure/Migrations/`.

- [ ] **Step 4: Apply migration**

```powershell
dotnet ef database update `
  --project src/MSG.BlazorApp.Infrastructure `
  --startup-project src/MSG.BlazorApp.Web
```

Expected: `Done.`

- [ ] **Step 5: Verify tables in database**

Connect to PostgreSQL and run:
```sql
\dt
```

Expected tables: `Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`.

- [ ] **Step 6: Run app and verify seed**

```powershell
dotnet run --project src/MSG.BlazorApp.Web
```

Open browser at `https://localhost:<port>/login`. Login with:
- Email: `admin@msgapp.com`
- Password: `Admin@123456`

Expected: Redirected to `/dashboard` with stats cards visible.

- [ ] **Step 7: Commit**

```powershell
git add src/MSG.BlazorApp.Infrastructure/Migrations/
git commit -m "feat(db): add initial EF Core migration"
```

---

### Task 14: Full Test Run & Final Verification

- [ ] **Step 1: Run all tests**

```powershell
dotnet test MSG.BlazorApp.slnx --verbosity normal
```

Expected: All tests pass, 0 failures.

- [ ] **Step 2: Build full solution in Release**

```powershell
dotnet build MSG.BlazorApp.slnx -c Release
```

Expected: `Build succeeded` with 0 errors.

- [ ] **Step 3: Smoke test the running application**

```powershell
dotnet run --project src/MSG.BlazorApp.Web
```

Verify each route manually:

| Route | Expected |
|---|---|
| `/login` | Login form renders with FluentValidation |
| `/register` | Register form renders |
| `/forgot-password` | Email field + submit renders |
| `/dashboard` | Stats cards visible (requires login) |
| `/users` | User table with search + New User button |
| New User dialog | Form opens, create works, list refreshes |
| Edit User dialog | Pre-populated form, save works |
| Toggle Active | Chip color changes, snackbar appears |
| Delete User | Confirmation dialog, snackbar confirms |
| Logout | Redirects to `/login` |

- [ ] **Step 4: Commit**

```powershell
git add -A
git commit -m "test: verify full test suite passes and smoke test complete"
```

---

### Task 15: CLAUDE.md, README.md & Memory Bank

**Files:**
- Create: `CLAUDE.md`
- Modify: `README.md`
- Create: `.claude/memory/project.md`
- Create: `.claude/memory/architecture.md`
- Create: `.claude/memory/conventions.md`

- [ ] **Step 1: Create CLAUDE.md**

`CLAUDE.md`:
```markdown
# MSG.BlazorApp - Claude Code Guide

## Project
.NET 10 MudBlazor Admin app. Clean Architecture. PostgreSQL via EF Core. ASP.NET Core Identity.

## Run
```powershell
dotnet run --project src/MSG.BlazorApp.Web
```

## Test
```powershell
dotnet test MSG.BlazorApp.slnx
```

## Migrations
```powershell
dotnet ef migrations add <Name> --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
```

## Critical Rules
- No global render mode - per-page @rendermode InteractiveServer
- AddIdentity<ApplicationUser, ApplicationRole>() - never AddDefaultIdentity
- AddCascadingAuthenticationState() in Program.cs - no wrapper component
- All services return ServiceResult<T> - no exceptions to UI
- FluentValidation in Blazor via Blazored.FluentValidation (<FluentValidationValidator />)
- Table names strip AspNet prefix (Users, Roles, etc.)

## Layer Dependencies
Domain <- Contracts <- Application <- Infrastructure <- Web
Tests -> Application, Infrastructure, Domain, Contracts

## Default Admin
Email: admin@msgapp.com | Password: Admin@123456 (configurable under Seed in appsettings.json)
```

- [ ] **Step 2: Update README.md**

`README.md`:
```markdown
# MSG.BlazorApp

.NET 10 MudBlazor Admin Application with Clean Architecture.

## Tech Stack
- .NET 10 / Blazor Web App (InteractiveServer per page)
- MudBlazor UI components
- ASP.NET Core Identity (ApplicationUser + ApplicationRole)
- Entity Framework Core + PostgreSQL (Npgsql)
- Serilog (rolling daily file sink)
- FluentValidation + Blazored.FluentValidation
- xUnit + Moq + FluentAssertions

## Prerequisites
- .NET 10 SDK
- PostgreSQL 16+
- dotnet-ef global tool

## Getting Started

1. Update the connection string in `src/MSG.BlazorApp.Web/appsettings.json`
2. Apply database migrations:
   ```powershell
   dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web
   ```
3. Run the app:
   ```powershell
   dotnet run --project src/MSG.BlazorApp.Web
   ```
4. Login with `admin@msgapp.com` / `Admin@123456`

## Project Structure

```
src/
  MSG.BlazorApp.Domain/          # Entities, interfaces
  MSG.BlazorApp.Contracts/       # DTOs, ServiceResult
  MSG.BlazorApp.Application/     # Service interfaces, validators
  MSG.BlazorApp.Infrastructure/  # EF Core, Identity, service implementations
  MSG.BlazorApp.Web/             # Blazor pages, layouts, Program.cs
tests/
  MSG.BlazorApp.Tests/           # xUnit unit tests
```

## Logs
Written to `Logs/log-YYYYMMDD.txt` (rolling daily, 30-day retention).
```

- [ ] **Step 3: Create memory bank files**

`.claude/memory/project.md`:
```markdown
# Project: MSG.BlazorApp

.NET 10 MudBlazor Admin application. Clean Architecture, 5 src layers + 1 test project.
Solution file: MSG.BlazorApp.slnx

Default admin: admin@msgapp.com / Admin@123456
Roles: Admin, Manager, User - seeded on startup via SeedDataService.
```

`.claude/memory/architecture.md`:
```markdown
# Architecture

Layer order (innermost to outermost):
Domain -> Contracts -> Application -> Infrastructure -> Web

- Domain: ApplicationUser (IdentityUser + IAuditableEntity), ApplicationRole, IAuditableEntity
- Contracts: DTOs, ServiceResult<T>, PagedResult<T>
- Application: Service interfaces, FluentValidation validators, ApplicationServiceExtensions
- Infrastructure: AppDbContext (IdentityDbContext), SeedDataService, service implementations
- Web: Program.cs, AdminLayout, AuthLayout, auth pages, admin pages
- Tests: xUnit, Moq, FluentAssertions, FluentValidation.TestHelper

All tables strip AspNet prefix: Users, Roles, UserRoles, UserClaims, UserLogins, UserTokens, RoleClaims.
```

`.claude/memory/conventions.md`:
```markdown
# Conventions

- No global render mode; per-page @rendermode InteractiveServer
- AddIdentity (not AddDefaultIdentity) - supports ApplicationRole
- AddCascadingAuthenticationState() in Program.cs (not a wrapper component)
- All service methods return ServiceResult / ServiceResult<T>
- FluentValidation in Blazor: Blazored.FluentValidation package (<FluentValidationValidator />)
- Avatar stored as string? (URL/path, not byte[])
- Serilog two-stage bootstrap: CreateBootstrapLogger() then ReadFrom.Configuration
- EF migrations: --project Infrastructure --startup-project Web
- Test mocks: MockHelpers.cs pattern (UserManager, SignInManager, RoleManager)
```

- [ ] **Step 4: Commit**

```powershell
git add CLAUDE.md README.md .claude/
git commit -m "docs: add CLAUDE.md, README.md, and .claude memory bank"
```

---

## Summary

| Task | Deliverable |
|------|-------------|
| 1 | Solution scaffold - 6 projects, references, NuGet packages |
| 2 | Domain layer - IAuditableEntity, ApplicationUser, ApplicationRole |
| 3 | Contracts layer - all DTOs, ServiceResult, PagedResult |
| 4 | Application layer - interfaces, validators, DI |
| 5 | Validator unit tests (TDD) |
| 6 | Infrastructure - AppDbContext, SeedDataService |
| 7 | Infrastructure - services, DI extensions |
| 8 | Service unit tests (AuthService, UserService) |
| 9 | Program.cs, appsettings.json |
| 10 | App.razor, Routes.razor, layouts, shared components |
| 11 | Auth pages (Login, Register, ForgotPassword, ResetPassword, Logout) |
| 12 | Admin pages (Dashboard, Users CRUD with dialogs) |
| 13 | EF Core migration and database verification |
| 14 | Full test run + smoke test |
| 15 | CLAUDE.md, README.md, memory bank |

