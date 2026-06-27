# Email Service Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add SMTP (MailKit) + SendGrid email providers, Fluid Liquid template rendering, and a Hangfire-backed typed job service so all email sending is fire-and-forget.

**Architecture:** Two-layer approach: `IEmailJobService` (Application layer) is what all callers inject and call for fire-and-forget email sending. `EmailSendJob` (Infrastructure) is the Hangfire job that renders a Liquid template via `IEmailTemplateService` (Fluid) and sends via the active `IEmailProvider` (SMTP or SendGrid). A config key `Email:Provider` selects which provider is wired at startup.

**Tech Stack:** MailKit 4.11.0, SendGrid 9.29.0, Fluid.Core 2.14.0, Hangfire (existing 1.8.23), xUnit + Moq + FluentAssertions (existing)

## Global Constraints

- Target framework: `net10.0`
- Clean Architecture: no MailKit / SendGrid / Fluid / Hangfire references outside `Infrastructure` and `Web`
- Email providers throw exceptions on failure — Hangfire catches and retries (no `ServiceResult<T>` in job code)
- All email sending is fire-and-forget via Hangfire — no caller awaits a send result
- `IEmailSender` and `EmailSenderStub` are fully removed by the end of Task 1
- Tests use xUnit, Moq, FluentAssertions — all already in `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj`
- Build command: `dotnet build MSG.BlazorApp.slnx`
- Test command: `dotnet test MSG.BlazorApp.slnx`
- Commit after each task

---

## File Map

| File | Action | Task |
|---|---|---|
| `src/MSG.BlazorApp.Application/Interfaces/IEmailProvider.cs` | Create | 1 |
| `src/MSG.BlazorApp.Application/Interfaces/IEmailTemplateService.cs` | Create | 1 |
| `src/MSG.BlazorApp.Application/Interfaces/IEmailJobService.cs` | Create | 1 |
| `src/MSG.BlazorApp.Application/Models/Email/WelcomeEmailModel.cs` | Create | 1 |
| `src/MSG.BlazorApp.Application/Models/Email/PasswordResetEmailModel.cs` | Create | 1 |
| `src/MSG.BlazorApp.Application/Models/Email/EmailConfirmationEmailModel.cs` | Create | 1 |
| `src/MSG.BlazorApp.Application/Models/Email/GenericEmailModel.cs` | Create | 1 |
| `src/MSG.BlazorApp.Infrastructure/Settings/EmailSettings.cs` | Create | 1 |
| `src/MSG.BlazorApp.Infrastructure/Settings/SmtpSettings.cs` | Create | 1 |
| `src/MSG.BlazorApp.Infrastructure/Settings/SendGridSettings.cs` | Create | 1 |
| `src/MSG.BlazorApp.Application/Interfaces/IEmailSender.cs` | Delete | 1 |
| `src/MSG.BlazorApp.Infrastructure/Services/EmailSenderStub.cs` | Delete | 1 |
| `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj` | Modify (add NuGet) | 1 |
| `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` | Modify (remove stub) | 1 |
| `src/MSG.BlazorApp.Infrastructure/Services/AuthService.cs` | Modify (use IEmailJobService) | 1 |
| `src/MSG.BlazorApp.Web/appsettings.json` | Modify (add config sections) | 1 |
| `tests/MSG.BlazorApp.Tests/Services/AuthServiceTests.cs` | Modify (update mocks) | 1 |
| `tests/MSG.BlazorApp.Tests/Services/HangfireBackgroundJobServiceTests.cs` | Modify (IEmailSender→IEmailProvider) | 1 |
| `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj` | Modify (add SendGrid ref) | 1 |
| `src/MSG.BlazorApp.Infrastructure/Templates/generic.es.liquid` | Create | 2 |
| `src/MSG.BlazorApp.Infrastructure/Templates/generic.en-US.liquid` | Create | 2 |
| `src/MSG.BlazorApp.Infrastructure/Templates/welcome.es.liquid` | Create | 2 |
| `src/MSG.BlazorApp.Infrastructure/Templates/welcome.en-US.liquid` | Create | 2 |
| `src/MSG.BlazorApp.Infrastructure/Templates/password-reset.es.liquid` | Create | 2 |
| `src/MSG.BlazorApp.Infrastructure/Templates/password-reset.en-US.liquid` | Create | 2 |
| `src/MSG.BlazorApp.Infrastructure/Templates/email-confirmation.es.liquid` | Create | 2 |
| `src/MSG.BlazorApp.Infrastructure/Templates/email-confirmation.en-US.liquid` | Create | 2 |
| `src/MSG.BlazorApp.Infrastructure/Email/FluidEmailTemplateService.cs` | Create | 3 |
| `tests/MSG.BlazorApp.Tests/Email/FluidEmailTemplateServiceTests.cs` | Create | 3 |
| `src/MSG.BlazorApp.Infrastructure/Email/EmailHtmlHelper.cs` | Create | 4 |
| `src/MSG.BlazorApp.Infrastructure/Email/SmtpEmailProvider.cs` | Create | 4 |
| `src/MSG.BlazorApp.Infrastructure/Email/SendGridEmailProvider.cs` | Create | 4 |
| `tests/MSG.BlazorApp.Tests/Email/SendGridEmailProviderTests.cs` | Create | 4 |
| `src/MSG.BlazorApp.Infrastructure/Email/EmailSendJob.cs` | Create | 5 |
| `src/MSG.BlazorApp.Infrastructure/Email/EmailJobService.cs` | Create | 5 |
| `tests/MSG.BlazorApp.Tests/Email/EmailSendJobTests.cs` | Create | 5 |
| `tests/MSG.BlazorApp.Tests/Email/EmailJobServiceTests.cs` | Create | 5 |
| `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` | Modify (wire up all services) | 6 |

---

### Task 1: Application contracts, settings classes, and IEmailSender removal

This task creates all Application-layer interfaces and model records, Infrastructure settings classes, adds NuGet packages, removes the old `IEmailSender`/`EmailSenderStub`, and migrates `AuthService` to use `IEmailJobService`. No new business logic — pure scaffolding. After this task the build and full test suite must be green.

**Files:**
- Create: `src/MSG.BlazorApp.Application/Interfaces/IEmailProvider.cs`
- Create: `src/MSG.BlazorApp.Application/Interfaces/IEmailTemplateService.cs`
- Create: `src/MSG.BlazorApp.Application/Interfaces/IEmailJobService.cs`
- Create: `src/MSG.BlazorApp.Application/Models/Email/WelcomeEmailModel.cs`
- Create: `src/MSG.BlazorApp.Application/Models/Email/PasswordResetEmailModel.cs`
- Create: `src/MSG.BlazorApp.Application/Models/Email/EmailConfirmationEmailModel.cs`
- Create: `src/MSG.BlazorApp.Application/Models/Email/GenericEmailModel.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Settings/EmailSettings.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Settings/SmtpSettings.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Settings/SendGridSettings.cs`
- Delete: `src/MSG.BlazorApp.Application/Interfaces/IEmailSender.cs`
- Delete: `src/MSG.BlazorApp.Infrastructure/Services/EmailSenderStub.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/AuthService.cs`
- Modify: `src/MSG.BlazorApp.Web/appsettings.json`
- Modify: `tests/MSG.BlazorApp.Tests/Services/AuthServiceTests.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/HangfireBackgroundJobServiceTests.cs`
- Modify: `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj`

**Interfaces:**
- Produces: `IEmailProvider.SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default): Task`
- Produces: `IEmailTemplateService.RenderAsync(string templateName, object model, string culture = "es"): Task<string>`
- Produces: `IEmailJobService` — four void enqueue methods (signatures below)
- Produces: model records `WelcomeEmailModel`, `PasswordResetEmailModel`, `EmailConfirmationEmailModel`, `GenericEmailModel`
- Produces: settings classes `EmailSettings`, `SmtpSettings`, `SendGridSettings`

- [ ] **Step 1: Create Application interfaces**

Create `src/MSG.BlazorApp.Application/Interfaces/IEmailProvider.cs`:
```csharp
namespace MSG.BlazorApp.Application.Interfaces;

public interface IEmailProvider
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
}
```

Create `src/MSG.BlazorApp.Application/Interfaces/IEmailTemplateService.cs`:
```csharp
namespace MSG.BlazorApp.Application.Interfaces;

public interface IEmailTemplateService
{
    Task<string> RenderAsync(string templateName, object model, string culture = "es");
}
```

Create `src/MSG.BlazorApp.Application/Interfaces/IEmailJobService.cs`:
```csharp
namespace MSG.BlazorApp.Application.Interfaces;

public interface IEmailJobService
{
    void EnqueueWelcomeEmail(string to, string displayName, string culture);
    void EnqueuePasswordResetEmail(string to, string displayName, string resetLink, string culture);
    void EnqueueEmailConfirmationEmail(string to, string displayName, string confirmLink, string culture);
    void EnqueueGenericEmail(string to, string subject, string title, string body, string culture);
}
```

- [ ] **Step 2: Create email model records**

Create `src/MSG.BlazorApp.Application/Models/Email/WelcomeEmailModel.cs`:
```csharp
namespace MSG.BlazorApp.Application.Models.Email;

public record WelcomeEmailModel(string DisplayName, string AppName, string LoginUrl);
```

Create `src/MSG.BlazorApp.Application/Models/Email/PasswordResetEmailModel.cs`:
```csharp
namespace MSG.BlazorApp.Application.Models.Email;

public record PasswordResetEmailModel(string DisplayName, string ResetLink, int ExpiryMinutes, string AppName);
```

Create `src/MSG.BlazorApp.Application/Models/Email/EmailConfirmationEmailModel.cs`:
```csharp
namespace MSG.BlazorApp.Application.Models.Email;

public record EmailConfirmationEmailModel(string DisplayName, string ConfirmLink, string AppName);
```

Create `src/MSG.BlazorApp.Application/Models/Email/GenericEmailModel.cs`:
```csharp
namespace MSG.BlazorApp.Application.Models.Email;

public record GenericEmailModel(string Title, string Body, string AppName);
```

- [ ] **Step 3: Create settings classes**

Create `src/MSG.BlazorApp.Infrastructure/Settings/EmailSettings.cs`:
```csharp
namespace MSG.BlazorApp.Infrastructure.Settings;

public class EmailSettings
{
    public string Provider { get; set; } = "Smtp";
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;
    public string TemplatesPath { get; set; } = "Templates";
    public string AppBaseUrl { get; set; } = string.Empty;
}
```

Create `src/MSG.BlazorApp.Infrastructure/Settings/SmtpSettings.cs`:
```csharp
namespace MSG.BlazorApp.Infrastructure.Settings;

public class SmtpSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
```

Create `src/MSG.BlazorApp.Infrastructure/Settings/SendGridSettings.cs`:
```csharp
namespace MSG.BlazorApp.Infrastructure.Settings;

public class SendGridSettings
{
    public string ApiKey { get; set; } = string.Empty;
}
```

- [ ] **Step 4: Add NuGet packages to Infrastructure**

In `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`, add inside the existing `<ItemGroup>` that contains `PackageReference` elements:
```xml
<PackageReference Include="MailKit" Version="4.11.0" />
<PackageReference Include="SendGrid" Version="9.29.0" />
<PackageReference Include="Fluid.Core" Version="2.14.0" />
```

- [ ] **Step 5: Add SendGrid to test project**

In `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj`, add inside the existing `<ItemGroup>` that contains `PackageReference` elements:
```xml
<PackageReference Include="SendGrid" Version="9.29.0" />
```

- [ ] **Step 6: Delete IEmailSender.cs and EmailSenderStub.cs**

Delete `src/MSG.BlazorApp.Application/Interfaces/IEmailSender.cs`.

Delete `src/MSG.BlazorApp.Infrastructure/Services/EmailSenderStub.cs`.

- [ ] **Step 7: Update InfrastructureServiceExtensions — remove stub registration**

In `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, remove this line:
```csharp
services.AddScoped<IEmailSender, EmailSenderStub>();
```

Also remove the `using MSG.BlazorApp.Application.Interfaces;` import if it is now unused (it won't be — other interfaces like `IBackgroundJobService` are still there, so keep it).

- [ ] **Step 8: Update appsettings.json**

In `src/MSG.BlazorApp.Web/appsettings.json`, add three sections after the existing `"Hangfire"` block:
```json
"Email": {
  "Provider": "Smtp",
  "FromAddress": "noreply@msgapp.com",
  "FromName": "MSG Admin",
  "TemplatesPath": "Templates",
  "AppBaseUrl": "https://localhost:5001"
},
"Smtp": {
  "Host": "smtp.example.com",
  "Port": 587,
  "UseSsl": true,
  "Username": "",
  "Password": ""
},
"SendGrid": {
  "ApiKey": ""
}
```

Credentials (`Username`, `Password`, `ApiKey`) are intentionally empty — they are supplied via User Secrets in dev and environment variables in production.

- [ ] **Step 9: Update AuthService to use IEmailJobService**

Replace the entire content of `src/MSG.BlazorApp.Infrastructure/Services/AuthService.cs` with:
```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailJobService _emailJobService;
    private readonly IOptions<EmailSettings> _emailSettings;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailJobService emailJobService,
        IOptions<EmailSettings> emailSettings)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailJobService = emailJobService;
        _emailSettings = emailSettings;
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

    public async Task<ServiceResult<string>> ValidateCredentialsAsync(LoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive)
            return ServiceResult<string>.Fail("Invalid email or password.");

        if (await _userManager.IsLockedOutAsync(user))
            return ServiceResult<string>.Fail("Account is locked. Try again later.");

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            await _userManager.AccessFailedAsync(user);
            if (await _userManager.IsLockedOutAsync(user))
                return ServiceResult<string>.Fail("Account is locked. Try again later.");
            return ServiceResult<string>.Fail("Invalid email or password.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);
        return ServiceResult<string>.Ok(user.Id);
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
        var resetLink = $"{_emailSettings.Value.AppBaseUrl}/reset-password?email={Uri.EscapeDataString(request.Email)}&token={Uri.EscapeDataString(token)}";
        var userSettings = UserSettingsSerializer.Deserialize(user.UserSettings);

        _emailJobService.EnqueuePasswordResetEmail(
            request.Email,
            user.FullName,
            resetLink,
            userSettings.CultureCode);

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

- [ ] **Step 10: Update AuthServiceTests**

Replace the entire content of `tests/MSG.BlazorApp.Tests/Services/AuthServiceTests.cs` with:
```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Infrastructure.Settings;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Services;

public class AuthServiceTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly Mock<SignInManager<ApplicationUser>> _signInManagerMock;
    private readonly Mock<IEmailJobService> _emailJobServiceMock;
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _userManagerMock = MockHelpers.CreateUserManager();
        _signInManagerMock = MockHelpers.CreateSignInManager(_userManagerMock);
        _emailJobServiceMock = new Mock<IEmailJobService>();
        var emailSettings = Options.Create(new EmailSettings { AppBaseUrl = "https://localhost:5001" });
        _sut = new AuthService(
            _userManagerMock.Object,
            _signInManagerMock.Object,
            _emailJobServiceMock.Object,
            emailSettings);
    }

    [Fact]
    public async Task LoginAsync_ReturnsFailure_WhenUserNotFound()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Invalid email or password.");
    }

    [Fact]
    public async Task LoginAsync_ReturnsFailure_WhenUserIsInactive()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = false };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task LoginAsync_ReturnsSuccess_WhenCredentialsValid()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _signInManagerMock.Setup(m => m.PasswordSignInAsync(user, "pass", false, true))
            .ReturnsAsync(SignInResult.Success);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task LoginAsync_ReturnsLockedOut_WhenAccountLocked()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _signInManagerMock.Setup(m => m.PasswordSignInAsync(user, "pass", false, true))
            .ReturnsAsync(SignInResult.LockedOut);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("locked");
    }

    [Fact]
    public async Task RegisterAsync_ReturnsFailure_WhenEmailAlreadyExists()
    {
        var existing = new ApplicationUser { Email = "x@x.com" };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(existing);

        var result = await _sut.RegisterAsync(new RegisterRequest
        {
            Email = "x@x.com", Password = "P@ssword1", FirstName = "A", LastName = "B",
            ConfirmPassword = "P@ssword1"
        });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Email already in use.");
    }

    [Fact]
    public async Task RegisterAsync_ReturnsSuccess_WhenValidRequest()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);
        _userManagerMock.Setup(m => m.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.AddToRoleAsync(It.IsAny<ApplicationUser>(), "User"))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.RegisterAsync(new RegisterRequest
        {
            Email = "new@x.com", Password = "P@ssword1", FirstName = "A", LastName = "B",
            ConfirmPassword = "P@ssword1"
        });

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsFailure_WhenUserNotFound()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Invalid email or password.");
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsFailure_WhenUserIsInactive()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = false };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsFailure_WhenUserIsLockedOut()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.IsLockedOutAsync(user)).ReturnsAsync(true);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("locked");
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsFailure_WhenPasswordInvalid()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.IsLockedOutAsync(user)).ReturnsAsync(false);
        _userManagerMock.Setup(m => m.CheckPasswordAsync(user, "wrong")).ReturnsAsync(false);
        _userManagerMock.Setup(m => m.AccessFailedAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "wrong" });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Invalid email or password.");
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsSuccess_WhenCredentialsValid()
    {
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.IsLockedOutAsync(user)).ReturnsAsync(false);
        _userManagerMock.Setup(m => m.CheckPasswordAsync(user, "pass")).ReturnsAsync(true);
        _userManagerMock.Setup(m => m.ResetAccessFailedCountAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeTrue();
        result.Data.Should().Be("user-1");
    }

    [Fact]
    public async Task ForgotPasswordAsync_ReturnsOk_WhenUserNotFound()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "ghost@x.com" });

        result.Success.Should().BeTrue();
        result.Message.Should().Contain("If an account exists");
    }

    [Fact]
    public async Task ForgotPasswordAsync_EnqueuesPasswordResetEmail_WhenUserExists()
    {
        var user = new ApplicationUser { Email = "x@x.com" };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.GeneratePasswordResetTokenAsync(user)).ReturnsAsync("token123");

        await _sut.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "x@x.com" });

        _emailJobServiceMock.Verify(e => e.EnqueuePasswordResetEmail(
            "x@x.com",
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string>()), Times.Once);
    }
}
```

- [ ] **Step 11: Update HangfireBackgroundJobServiceTests — replace IEmailSender with IEmailProvider**

In `tests/MSG.BlazorApp.Tests/Services/HangfireBackgroundJobServiceTests.cs`, replace every occurrence of `IEmailSender` with `IEmailProvider`, and replace every occurrence of `x.SendEmailAsync("a@b.com", "Subject", "Body")` with `x.SendAsync("a@b.com", "Subject", "<p>Body</p>", CancellationToken.None)`.

The full file after changes:
```csharp
using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class HangfireBackgroundJobServiceTests
{
    private readonly Mock<IBackgroundJobClient> _client = new();
    private readonly Mock<IRecurringJobManager> _recurring = new();
    private readonly HangfireBackgroundJobService _sut;

    public HangfireBackgroundJobServiceTests()
    {
        _sut = new HangfireBackgroundJobService(_client.Object, _recurring.Object);
    }

    [Fact]
    public void Enqueue_DelegatesToBackgroundJobClient()
    {
        _client
            .Setup(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()))
            .Returns("job-1");

        var jobId = _sut.Enqueue<IEmailProvider>(x => x.SendAsync("a@b.com", "Subject", "<p>Body</p>", CancellationToken.None));

        jobId.Should().Be("job-1");
        _client.Verify(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once);
    }

    [Fact]
    public void Schedule_WithTimeSpan_DelegatesToBackgroundJobClient()
    {
        _client
            .Setup(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()))
            .Returns("job-2");

        var jobId = _sut.Schedule<IEmailProvider>(
            x => x.SendAsync("a@b.com", "Subject", "<p>Body</p>", CancellationToken.None),
            TimeSpan.FromMinutes(30));

        jobId.Should().Be("job-2");
        _client.Verify(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once);
    }

    [Fact]
    public void Schedule_WithDateTimeOffset_DelegatesToBackgroundJobClient()
    {
        _client
            .Setup(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()))
            .Returns("job-3");

        var jobId = _sut.Schedule<IEmailProvider>(
            x => x.SendAsync("a@b.com", "Subject", "<p>Body</p>", CancellationToken.None),
            DateTimeOffset.UtcNow.AddHours(1));

        jobId.Should().Be("job-3");
        _client.Verify(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once);
    }

    [Fact]
    public void AddOrUpdateRecurring_DelegatesToRecurringJobManager()
    {
        var cron = Cron.Daily();

        _sut.AddOrUpdateRecurring<IEmailProvider>(
            "test-job",
            x => x.SendAsync("a@b.com", "Subject", "<p>Body</p>", CancellationToken.None),
            cron);

        _recurring.Verify(
            r => r.AddOrUpdate(
                "test-job",
                It.IsAny<Job>(),
                cron,
                It.IsAny<RecurringJobOptions>()),
            Times.Once);
    }

    [Fact]
    public void RemoveRecurringIfExists_DelegatesToRecurringJobManager()
    {
        _sut.RemoveRecurringIfExists("test-job");

        _recurring.Verify(r => r.RemoveIfExists("test-job"), Times.Once);
    }
}
```

- [ ] **Step 12: Build and run tests**

```
dotnet build MSG.BlazorApp.slnx
dotnet test MSG.BlazorApp.slnx
```

Expected: build succeeds, all tests pass (existing tests pass, no new tests added yet).

- [ ] **Step 13: Commit**

```
git add src/MSG.BlazorApp.Application/Interfaces/IEmailProvider.cs
git add src/MSG.BlazorApp.Application/Interfaces/IEmailTemplateService.cs
git add src/MSG.BlazorApp.Application/Interfaces/IEmailJobService.cs
git add src/MSG.BlazorApp.Application/Models/Email/
git add src/MSG.BlazorApp.Infrastructure/Settings/
git add src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj
git add src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs
git add src/MSG.BlazorApp.Infrastructure/Services/AuthService.cs
git add src/MSG.BlazorApp.Web/appsettings.json
git add tests/MSG.BlazorApp.Tests/Services/AuthServiceTests.cs
git add tests/MSG.BlazorApp.Tests/Services/HangfireBackgroundJobServiceTests.cs
git add tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj
git rm src/MSG.BlazorApp.Application/Interfaces/IEmailSender.cs
git rm src/MSG.BlazorApp.Infrastructure/Services/EmailSenderStub.cs
git commit -m "feat(email): add Application contracts, settings, migrate AuthService to IEmailJobService"
```

---

### Task 2: Liquid email templates

Create eight `.liquid` template files (two cultures × four email types) and mark them as Content so they copy to the output directory.

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/generic.es.liquid`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/generic.en-US.liquid`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/welcome.es.liquid`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/welcome.en-US.liquid`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/password-reset.es.liquid`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/password-reset.en-US.liquid`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/email-confirmation.es.liquid`
- Create: `src/MSG.BlazorApp.Infrastructure/Templates/email-confirmation.en-US.liquid`
- Modify: `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`

**Interfaces:**
- Consumes: model variable names from Task 1 model records
- Produces: `.liquid` files loadable by `PhysicalFileProvider` at path `{outputDir}/Templates/`

- [ ] **Step 1: Add Content ItemGroup to Infrastructure.csproj**

In `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`, add a new `<ItemGroup>` before the closing `</Project>` tag:
```xml
<ItemGroup>
  <Content Include="Templates\**\*.liquid">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </Content>
</ItemGroup>
```

- [ ] **Step 2: Create generic templates**

Create `src/MSG.BlazorApp.Infrastructure/Templates/generic.es.liquid`:
```liquid
<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>{{ title }}</title>
  <style>
    body { font-family: Arial, sans-serif; background-color: #f4f4f4; margin: 0; padding: 0; }
    .container { max-width: 600px; margin: 40px auto; background: #ffffff; border-radius: 8px; overflow: hidden; }
    .header { background-color: #1976d2; padding: 24px; text-align: center; }
    .header h1 { color: #ffffff; margin: 0; font-size: 24px; }
    .body { padding: 32px; color: #333333; line-height: 1.6; }
    .footer { background-color: #f4f4f4; padding: 16px; text-align: center; font-size: 12px; color: #999999; }
  </style>
</head>
<body>
  <div class="container">
    <div class="header"><h1>{{ appName }}</h1></div>
    <div class="body">
      <h2>{{ title }}</h2>
      <p>{{ body }}</p>
    </div>
    <div class="footer"><p>&copy; {{ appName }}. Todos los derechos reservados.</p></div>
  </div>
</body>
</html>
```

Create `src/MSG.BlazorApp.Infrastructure/Templates/generic.en-US.liquid`:
```liquid
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>{{ title }}</title>
  <style>
    body { font-family: Arial, sans-serif; background-color: #f4f4f4; margin: 0; padding: 0; }
    .container { max-width: 600px; margin: 40px auto; background: #ffffff; border-radius: 8px; overflow: hidden; }
    .header { background-color: #1976d2; padding: 24px; text-align: center; }
    .header h1 { color: #ffffff; margin: 0; font-size: 24px; }
    .body { padding: 32px; color: #333333; line-height: 1.6; }
    .footer { background-color: #f4f4f4; padding: 16px; text-align: center; font-size: 12px; color: #999999; }
  </style>
</head>
<body>
  <div class="container">
    <div class="header"><h1>{{ appName }}</h1></div>
    <div class="body">
      <h2>{{ title }}</h2>
      <p>{{ body }}</p>
    </div>
    <div class="footer"><p>&copy; {{ appName }}. All rights reserved.</p></div>
  </div>
</body>
</html>
```

- [ ] **Step 3: Create welcome templates**

Create `src/MSG.BlazorApp.Infrastructure/Templates/welcome.es.liquid`:
```liquid
<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Bienvenido</title>
  <style>
    body { font-family: Arial, sans-serif; background-color: #f4f4f4; margin: 0; padding: 0; }
    .container { max-width: 600px; margin: 40px auto; background: #ffffff; border-radius: 8px; overflow: hidden; }
    .header { background-color: #1976d2; padding: 24px; text-align: center; }
    .header h1 { color: #ffffff; margin: 0; font-size: 24px; }
    .body { padding: 32px; color: #333333; line-height: 1.6; }
    .btn { display: inline-block; margin-top: 24px; padding: 12px 24px; background-color: #1976d2; color: #ffffff; text-decoration: none; border-radius: 4px; font-size: 16px; }
    .footer { background-color: #f4f4f4; padding: 16px; text-align: center; font-size: 12px; color: #999999; }
  </style>
</head>
<body>
  <div class="container">
    <div class="header"><h1>{{ appName }}</h1></div>
    <div class="body">
      <h2>¡Bienvenido, {{ displayName }}!</h2>
      <p>Tu cuenta ha sido creada exitosamente. Ya puedes iniciar sesión y comenzar a usar la aplicación.</p>
      <a class="btn" href="{{ loginUrl }}">Iniciar sesión</a>
    </div>
    <div class="footer"><p>&copy; {{ appName }}. Todos los derechos reservados.</p></div>
  </div>
</body>
</html>
```

Create `src/MSG.BlazorApp.Infrastructure/Templates/welcome.en-US.liquid`:
```liquid
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Welcome</title>
  <style>
    body { font-family: Arial, sans-serif; background-color: #f4f4f4; margin: 0; padding: 0; }
    .container { max-width: 600px; margin: 40px auto; background: #ffffff; border-radius: 8px; overflow: hidden; }
    .header { background-color: #1976d2; padding: 24px; text-align: center; }
    .header h1 { color: #ffffff; margin: 0; font-size: 24px; }
    .body { padding: 32px; color: #333333; line-height: 1.6; }
    .btn { display: inline-block; margin-top: 24px; padding: 12px 24px; background-color: #1976d2; color: #ffffff; text-decoration: none; border-radius: 4px; font-size: 16px; }
    .footer { background-color: #f4f4f4; padding: 16px; text-align: center; font-size: 12px; color: #999999; }
  </style>
</head>
<body>
  <div class="container">
    <div class="header"><h1>{{ appName }}</h1></div>
    <div class="body">
      <h2>Welcome, {{ displayName }}!</h2>
      <p>Your account has been successfully created. You can now log in and start using the application.</p>
      <a class="btn" href="{{ loginUrl }}">Log in</a>
    </div>
    <div class="footer"><p>&copy; {{ appName }}. All rights reserved.</p></div>
  </div>
</body>
</html>
```

- [ ] **Step 4: Create password-reset templates**

Create `src/MSG.BlazorApp.Infrastructure/Templates/password-reset.es.liquid`:
```liquid
<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Restablecer contraseña</title>
  <style>
    body { font-family: Arial, sans-serif; background-color: #f4f4f4; margin: 0; padding: 0; }
    .container { max-width: 600px; margin: 40px auto; background: #ffffff; border-radius: 8px; overflow: hidden; }
    .header { background-color: #1976d2; padding: 24px; text-align: center; }
    .header h1 { color: #ffffff; margin: 0; font-size: 24px; }
    .body { padding: 32px; color: #333333; line-height: 1.6; }
    .btn { display: inline-block; margin-top: 24px; padding: 12px 24px; background-color: #1976d2; color: #ffffff; text-decoration: none; border-radius: 4px; font-size: 16px; }
    .warning { margin-top: 16px; font-size: 13px; color: #666666; }
    .footer { background-color: #f4f4f4; padding: 16px; text-align: center; font-size: 12px; color: #999999; }
  </style>
</head>
<body>
  <div class="container">
    <div class="header"><h1>{{ appName }}</h1></div>
    <div class="body">
      <h2>Hola, {{ displayName }}</h2>
      <p>Recibimos una solicitud para restablecer la contraseña de tu cuenta. Haz clic en el botón de abajo para continuar.</p>
      <a class="btn" href="{{ resetLink }}">Restablecer contraseña</a>
      <p class="warning">Este enlace expira en {{ expiryMinutes }} minutos. Si no solicitaste este cambio, ignora este correo.</p>
    </div>
    <div class="footer"><p>&copy; {{ appName }}. Todos los derechos reservados.</p></div>
  </div>
</body>
</html>
```

Create `src/MSG.BlazorApp.Infrastructure/Templates/password-reset.en-US.liquid`:
```liquid
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Reset your password</title>
  <style>
    body { font-family: Arial, sans-serif; background-color: #f4f4f4; margin: 0; padding: 0; }
    .container { max-width: 600px; margin: 40px auto; background: #ffffff; border-radius: 8px; overflow: hidden; }
    .header { background-color: #1976d2; padding: 24px; text-align: center; }
    .header h1 { color: #ffffff; margin: 0; font-size: 24px; }
    .body { padding: 32px; color: #333333; line-height: 1.6; }
    .btn { display: inline-block; margin-top: 24px; padding: 12px 24px; background-color: #1976d2; color: #ffffff; text-decoration: none; border-radius: 4px; font-size: 16px; }
    .warning { margin-top: 16px; font-size: 13px; color: #666666; }
    .footer { background-color: #f4f4f4; padding: 16px; text-align: center; font-size: 12px; color: #999999; }
  </style>
</head>
<body>
  <div class="container">
    <div class="header"><h1>{{ appName }}</h1></div>
    <div class="body">
      <h2>Hi, {{ displayName }}</h2>
      <p>We received a request to reset the password for your account. Click the button below to proceed.</p>
      <a class="btn" href="{{ resetLink }}">Reset password</a>
      <p class="warning">This link expires in {{ expiryMinutes }} minutes. If you did not request this change, you can safely ignore this email.</p>
    </div>
    <div class="footer"><p>&copy; {{ appName }}. All rights reserved.</p></div>
  </div>
</body>
</html>
```

- [ ] **Step 5: Create email-confirmation templates**

Create `src/MSG.BlazorApp.Infrastructure/Templates/email-confirmation.es.liquid`:
```liquid
<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Confirma tu correo electrónico</title>
  <style>
    body { font-family: Arial, sans-serif; background-color: #f4f4f4; margin: 0; padding: 0; }
    .container { max-width: 600px; margin: 40px auto; background: #ffffff; border-radius: 8px; overflow: hidden; }
    .header { background-color: #1976d2; padding: 24px; text-align: center; }
    .header h1 { color: #ffffff; margin: 0; font-size: 24px; }
    .body { padding: 32px; color: #333333; line-height: 1.6; }
    .btn { display: inline-block; margin-top: 24px; padding: 12px 24px; background-color: #1976d2; color: #ffffff; text-decoration: none; border-radius: 4px; font-size: 16px; }
    .footer { background-color: #f4f4f4; padding: 16px; text-align: center; font-size: 12px; color: #999999; }
  </style>
</head>
<body>
  <div class="container">
    <div class="header"><h1>{{ appName }}</h1></div>
    <div class="body">
      <h2>Hola, {{ displayName }}</h2>
      <p>Confirma tu dirección de correo electrónico haciendo clic en el botón de abajo.</p>
      <a class="btn" href="{{ confirmLink }}">Confirmar correo electrónico</a>
      <p style="margin-top: 16px; font-size: 13px; color: #666666;">Si no creaste una cuenta, puedes ignorar este correo.</p>
    </div>
    <div class="footer"><p>&copy; {{ appName }}. Todos los derechos reservados.</p></div>
  </div>
</body>
</html>
```

Create `src/MSG.BlazorApp.Infrastructure/Templates/email-confirmation.en-US.liquid`:
```liquid
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Confirm your email</title>
  <style>
    body { font-family: Arial, sans-serif; background-color: #f4f4f4; margin: 0; padding: 0; }
    .container { max-width: 600px; margin: 40px auto; background: #ffffff; border-radius: 8px; overflow: hidden; }
    .header { background-color: #1976d2; padding: 24px; text-align: center; }
    .header h1 { color: #ffffff; margin: 0; font-size: 24px; }
    .body { padding: 32px; color: #333333; line-height: 1.6; }
    .btn { display: inline-block; margin-top: 24px; padding: 12px 24px; background-color: #1976d2; color: #ffffff; text-decoration: none; border-radius: 4px; font-size: 16px; }
    .footer { background-color: #f4f4f4; padding: 16px; text-align: center; font-size: 12px; color: #999999; }
  </style>
</head>
<body>
  <div class="container">
    <div class="header"><h1>{{ appName }}</h1></div>
    <div class="body">
      <h2>Hi, {{ displayName }}</h2>
      <p>Please confirm your email address by clicking the button below.</p>
      <a class="btn" href="{{ confirmLink }}">Confirm email</a>
      <p style="margin-top: 16px; font-size: 13px; color: #666666;">If you did not create an account, you can safely ignore this email.</p>
    </div>
    <div class="footer"><p>&copy; {{ appName }}. All rights reserved.</p></div>
  </div>
</body>
</html>
```

- [ ] **Step 6: Build**

```
dotnet build MSG.BlazorApp.slnx
```

Expected: build succeeds. Verify that the `Templates/` folder and 8 `.liquid` files appear under `src/MSG.BlazorApp.Infrastructure/bin/Debug/net10.0/Templates/` after the build.

- [ ] **Step 7: Commit**

```
git add src/MSG.BlazorApp.Infrastructure/Templates/
git add src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj
git commit -m "feat(email): add Liquid email templates (es + en-US) for all four email types"
```

---

### Task 3: FluidEmailTemplateService + tests

Implement `FluidEmailTemplateService` — loads `.liquid` files from disk via `PhysicalFileProvider`, registers model types for Fluid's member access strategy, caches parsed templates, falls back to `es` when a culture variant is missing, and throws `FileNotFoundException` when the template does not exist at all.

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Email/FluidEmailTemplateService.cs`
- Create: `tests/MSG.BlazorApp.Tests/Email/FluidEmailTemplateServiceTests.cs`

**Interfaces:**
- Consumes: `IEmailTemplateService` (Task 1), `EmailSettings` (Task 1), model records (Task 1), `Fluid.Core` NuGet (Task 1)
- Produces: `FluidEmailTemplateService` — implements `IEmailTemplateService`

- [ ] **Step 1: Write the failing test**

Create `tests/MSG.BlazorApp.Tests/Email/FluidEmailTemplateServiceTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Models.Email;
using MSG.BlazorApp.Infrastructure.Email;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Tests.Email;

public class FluidEmailTemplateServiceTests : IDisposable
{
    private readonly string _tempDir;

    public FluidEmailTemplateServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private FluidEmailTemplateService CreateSut() =>
        new(Options.Create(new EmailSettings { TemplatesPath = _tempDir }));

    [Fact]
    public async Task RenderAsync_RendersModelPropertiesIntoOutput()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_tempDir, "welcome.es.liquid"),
            "<p>Hola {{ displayName }}, login: {{ loginUrl }}</p>");

        var model = new WelcomeEmailModel("Ana", "MSG Admin", "https://localhost/login");
        var result = await CreateSut().RenderAsync("welcome", model, "es");

        result.Should().Contain("Ana");
        result.Should().Contain("https://localhost/login");
    }

    [Fact]
    public async Task RenderAsync_FallsBackToEs_WhenRequestedCultureFileMissing()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_tempDir, "welcome.es.liquid"),
            "<p>Hola {{ displayName }}</p>");
        // No welcome.fr.liquid

        var model = new WelcomeEmailModel("Ana", "MSG Admin", "https://localhost/login");
        var result = await CreateSut().RenderAsync("welcome", model, "fr");

        result.Should().Contain("Hola Ana");
    }

    [Fact]
    public async Task RenderAsync_ThrowsFileNotFoundException_WhenTemplateDoesNotExist()
    {
        var model = new WelcomeEmailModel("Ana", "MSG Admin", "https://localhost/login");

        var act = async () => await CreateSut().RenderAsync("nonexistent", model, "es");

        await act.Should().ThrowAsync<FileNotFoundException>();
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~FluidEmailTemplateServiceTests"
```

Expected: compilation error or test failure — `FluidEmailTemplateService` does not exist yet.

- [ ] **Step 3: Implement FluidEmailTemplateService**

Create `src/MSG.BlazorApp.Infrastructure/Email/FluidEmailTemplateService.cs`:
```csharp
using System.Text.Encodings.Web;
using Fluid;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Models.Email;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Email;

public class FluidEmailTemplateService : IEmailTemplateService
{
    private readonly FluidParser _parser;
    private readonly TemplateOptions _templateOptions;

    public FluidEmailTemplateService(IOptions<EmailSettings> emailSettings)
    {
        var settings = emailSettings.Value;
        var templatesPath = Path.IsPathRooted(settings.TemplatesPath)
            ? settings.TemplatesPath
            : Path.Combine(AppContext.BaseDirectory, settings.TemplatesPath);

        _parser = new FluidParser();
        _templateOptions = new TemplateOptions
        {
            FileProvider = new PhysicalFileProvider(templatesPath),
            TemplateCache = new DefaultTemplateCache(capacity: 100),
            DefaultFileExtension = ".liquid",
        };

        _templateOptions.MemberAccessStrategy.Register<WelcomeEmailModel>();
        _templateOptions.MemberAccessStrategy.Register<PasswordResetEmailModel>();
        _templateOptions.MemberAccessStrategy.Register<EmailConfirmationEmailModel>();
        _templateOptions.MemberAccessStrategy.Register<GenericEmailModel>();
    }

    public async Task<string> RenderAsync(string templateName, object model, string culture = "es")
    {
        var fileInfo = GetFileInfo(templateName, culture);

        string source;
        using (var stream = fileInfo.CreateReadStream())
        using (var reader = new StreamReader(stream))
            source = await reader.ReadToEndAsync();

        if (!_parser.TryParse(source, out var template, out var error))
            throw new InvalidOperationException($"Failed to parse template '{templateName}.{culture}.liquid': {error}");

        var context = new TemplateContext(model, _templateOptions);
        var writer = new StringWriter();
        await template.RenderAsync(writer, HtmlEncoder.Default, context);
        return writer.ToString();
    }

    private IFileInfo GetFileInfo(string templateName, string culture)
    {
        var fileName = $"{templateName}.{culture}.liquid";
        var fileInfo = _templateOptions.FileProvider.GetFileInfo(fileName);
        if (fileInfo.Exists)
            return fileInfo;

        var fallback = $"{templateName}.es.liquid";
        fileInfo = _templateOptions.FileProvider.GetFileInfo(fallback);
        if (fileInfo.Exists)
            return fileInfo;

        throw new FileNotFoundException($"Email template '{templateName}.{culture}.liquid' not found and no 'es' fallback exists.");
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~FluidEmailTemplateServiceTests"
```

Expected: 3 tests pass.

- [ ] **Step 5: Run full suite**

```
dotnet test MSG.BlazorApp.slnx
```

Expected: all tests pass.

- [ ] **Step 6: Commit**

```
git add src/MSG.BlazorApp.Infrastructure/Email/FluidEmailTemplateService.cs
git add tests/MSG.BlazorApp.Tests/Email/FluidEmailTemplateServiceTests.cs
git commit -m "feat(email): add FluidEmailTemplateService with Liquid template rendering and culture fallback"
```

---

### Task 4: Email providers + HTML helper + SendGrid unit test

Implement `EmailHtmlHelper` (shared strip-tags utility), `SmtpEmailProvider` (MailKit), and `SendGridEmailProvider` (SendGrid SDK). Unit-test only the SendGrid provider (SMTP integration requires an external server).

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Email/EmailHtmlHelper.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Email/SmtpEmailProvider.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Email/SendGridEmailProvider.cs`
- Create: `tests/MSG.BlazorApp.Tests/Email/SendGridEmailProviderTests.cs`

**Interfaces:**
- Consumes: `IEmailProvider` (Task 1), `EmailSettings` / `SmtpSettings` / `SendGridSettings` (Task 1), `MailKit` and `SendGrid` NuGet (Task 1)
- Produces: `SmtpEmailProvider : IEmailProvider`, `SendGridEmailProvider : IEmailProvider`

- [ ] **Step 1: Write the failing test**

Create `tests/MSG.BlazorApp.Tests/Email/SendGridEmailProviderTests.cs`:
```csharp
using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Infrastructure.Email;
using MSG.BlazorApp.Infrastructure.Settings;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace MSG.BlazorApp.Tests.Email;

public class SendGridEmailProviderTests
{
    private readonly Mock<ISendGridClient> _client = new();
    private readonly SendGridEmailProvider _sut;

    public SendGridEmailProviderTests()
    {
        var emailSettings = Options.Create(new EmailSettings
        {
            FromAddress = "noreply@test.com",
            FromName = "Test App",
        });
        _sut = new SendGridEmailProvider(_client.Object, emailSettings);
    }

    [Fact]
    public async Task SendAsync_SendsMessageViaClient()
    {
        _client
            .Setup(c => c.SendEmailAsync(It.IsAny<SendGridMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Response(HttpStatusCode.Accepted, null, null));

        await _sut.SendAsync("to@test.com", "Test Subject", "<p>Hello</p>");

        _client.Verify(c => c.SendEmailAsync(
            It.Is<SendGridMessage>(m =>
                m.From.Email == "noreply@test.com" &&
                m.Subject == "Test Subject"),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~SendGridEmailProviderTests"
```

Expected: compilation error — `SendGridEmailProvider` does not exist yet.

- [ ] **Step 3: Implement EmailHtmlHelper**

Create `src/MSG.BlazorApp.Infrastructure/Email/EmailHtmlHelper.cs`:
```csharp
using System.Net;
using System.Text.RegularExpressions;

namespace MSG.BlazorApp.Infrastructure.Email;

internal static class EmailHtmlHelper
{
    private static readonly Regex HtmlTagRegex = new(@"<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

    public static string StripHtmlTags(string html)
    {
        var text = HtmlTagRegex.Replace(html, " ");
        text = WhitespaceRegex.Replace(text, " ").Trim();
        return WebUtility.HtmlDecode(text);
    }
}
```

- [ ] **Step 4: Implement SmtpEmailProvider**

Create `src/MSG.BlazorApp.Infrastructure/Email/SmtpEmailProvider.cs`:
```csharp
using Hangfire;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Email;

public class SmtpEmailProvider : IEmailProvider
{
    private readonly IOptions<EmailSettings> _emailSettings;
    private readonly IOptions<SmtpSettings> _smtpSettings;

    public SmtpEmailProvider(IOptions<EmailSettings> emailSettings, IOptions<SmtpSettings> smtpSettings)
    {
        _emailSettings = emailSettings;
        _smtpSettings = smtpSettings;
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var settings = _emailSettings.Value;
        var smtp = _smtpSettings.Value;

        var builder = new BodyBuilder
        {
            HtmlBody = htmlBody,
            TextBody = EmailHtmlHelper.StripHtmlTags(htmlBody),
        };

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = builder.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(
            smtp.Host,
            smtp.Port,
            smtp.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls,
            ct);
        await client.AuthenticateAsync(smtp.Username, smtp.Password, ct);
        await client.SendAsync(message, ct);
        await client.DisconnectAsync(quit: true, ct);
    }
}
```

**Important:** `SmtpClient` here is `MailKit.Net.Smtp.SmtpClient`, not `System.Net.Mail.SmtpClient`. The `using MailKit.Net.Smtp;` import resolves this unambiguously.

- [ ] **Step 5: Implement SendGridEmailProvider**

Create `src/MSG.BlazorApp.Infrastructure/Email/SendGridEmailProvider.cs`:
```csharp
using Hangfire;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Settings;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace MSG.BlazorApp.Infrastructure.Email;

public class SendGridEmailProvider : IEmailProvider
{
    private readonly ISendGridClient _client;
    private readonly IOptions<EmailSettings> _emailSettings;

    public SendGridEmailProvider(ISendGridClient client, IOptions<EmailSettings> emailSettings)
    {
        _client = client;
        _emailSettings = emailSettings;
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var settings = _emailSettings.Value;

        var msg = new SendGridMessage
        {
            From = new EmailAddress(settings.FromAddress, settings.FromName),
            Subject = subject,
            HtmlContent = htmlBody,
            PlainTextContent = EmailHtmlHelper.StripHtmlTags(htmlBody),
        };
        msg.AddTo(new EmailAddress(to));

        await _client.SendEmailAsync(msg, ct).ConfigureAwait(false);
    }
}
```

- [ ] **Step 6: Run tests to verify they pass**

```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~SendGridEmailProviderTests"
```

Expected: 1 test passes.

- [ ] **Step 7: Run full suite**

```
dotnet test MSG.BlazorApp.slnx
```

Expected: all tests pass.

- [ ] **Step 8: Commit**

```
git add src/MSG.BlazorApp.Infrastructure/Email/EmailHtmlHelper.cs
git add src/MSG.BlazorApp.Infrastructure/Email/SmtpEmailProvider.cs
git add src/MSG.BlazorApp.Infrastructure/Email/SendGridEmailProvider.cs
git add tests/MSG.BlazorApp.Tests/Email/SendGridEmailProviderTests.cs
git commit -m "feat(email): add SmtpEmailProvider (MailKit), SendGridEmailProvider, and EmailHtmlHelper"
```

---

### Task 5: EmailSendJob + EmailJobService + tests

Implement `EmailSendJob` — the Hangfire job class that renders a template and calls the provider — and `EmailJobService` — the thin enqueue wrapper callers use. Both live in `Infrastructure/Email/`.

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Email/EmailSendJob.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Email/EmailJobService.cs`
- Create: `tests/MSG.BlazorApp.Tests/Email/EmailSendJobTests.cs`
- Create: `tests/MSG.BlazorApp.Tests/Email/EmailJobServiceTests.cs`

**Interfaces:**
- Consumes: `IEmailProvider` (Task 1), `IEmailTemplateService` (Task 1), `IEmailJobService` (Task 1), `IBackgroundJobService` (existing), `EmailSettings` (Task 1), model records (Task 1), `Hangfire` (existing)
- Produces:
  - `EmailSendJob` with four async methods: `SendWelcomeEmailAsync`, `SendPasswordResetEmailAsync`, `SendEmailConfirmationEmailAsync`, `SendGenericEmailAsync`
  - `EmailJobService : IEmailJobService` with four void methods

- [ ] **Step 1: Write the failing tests**

Create `tests/MSG.BlazorApp.Tests/Email/EmailSendJobTests.cs`:
```csharp
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Email;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Tests.Email;

public class EmailSendJobTests
{
    private readonly Mock<IEmailProvider> _provider = new();
    private readonly Mock<IEmailTemplateService> _templates = new();
    private readonly EmailSendJob _sut;

    public EmailSendJobTests()
    {
        var emailSettings = Options.Create(new EmailSettings
        {
            AppBaseUrl = "https://localhost:5001",
            FromAddress = "noreply@test.com",
            FromName = "Test App",
        });
        _sut = new EmailSendJob(_provider.Object, _templates.Object, emailSettings, new Mock<ILogger<EmailSendJob>>().Object);
    }

    [Fact]
    public async Task SendWelcomeEmailAsync_RendersWelcomeTemplateAndSendsEmail()
    {
        _templates
            .Setup(t => t.RenderAsync("welcome", It.IsAny<object>(), "es"))
            .ReturnsAsync("<p>Bienvenido</p>");

        await _sut.SendWelcomeEmailAsync("to@test.com", "John", "es", CancellationToken.None);

        _templates.Verify(t => t.RenderAsync("welcome", It.IsAny<object>(), "es"), Times.Once);
        _provider.Verify(p => p.SendAsync("to@test.com", "Bienvenido", "<p>Bienvenido</p>", CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task SendPasswordResetEmailAsync_RendersPasswordResetTemplateAndSendsEmail()
    {
        _templates
            .Setup(t => t.RenderAsync("password-reset", It.IsAny<object>(), "en-US"))
            .ReturnsAsync("<p>Reset</p>");

        await _sut.SendPasswordResetEmailAsync("to@test.com", "John", "https://reset", "en-US", CancellationToken.None);

        _templates.Verify(t => t.RenderAsync("password-reset", It.IsAny<object>(), "en-US"), Times.Once);
        _provider.Verify(p => p.SendAsync("to@test.com", "Reset your password", "<p>Reset</p>", CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task SendGenericEmailAsync_PassesCallerSubjectDirectlyToProvider()
    {
        _templates
            .Setup(t => t.RenderAsync("generic", It.IsAny<object>(), "es"))
            .ReturnsAsync("<p>Generic</p>");

        await _sut.SendGenericEmailAsync("to@test.com", "Custom Subject", "Title", "Body", "es", CancellationToken.None);

        _provider.Verify(p => p.SendAsync("to@test.com", "Custom Subject", "<p>Generic</p>", CancellationToken.None), Times.Once);
    }
}
```

Create `tests/MSG.BlazorApp.Tests/Email/EmailJobServiceTests.cs`:
```csharp
using System.Linq.Expressions;
using FluentAssertions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Email;

namespace MSG.BlazorApp.Tests.Email;

public class EmailJobServiceTests
{
    private readonly Mock<IBackgroundJobService> _jobs = new();
    private readonly EmailJobService _sut;

    public EmailJobServiceTests()
    {
        _sut = new EmailJobService(_jobs.Object);
    }

    [Fact]
    public void EnqueueWelcomeEmail_EnqueuesOnBackgroundJobService()
    {
        _jobs.Setup(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()))
             .Returns("job-1");

        _sut.EnqueueWelcomeEmail("to@test.com", "John", "es");

        _jobs.Verify(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()), Times.Once);
    }

    [Fact]
    public void EnqueuePasswordResetEmail_EnqueuesOnBackgroundJobService()
    {
        _jobs.Setup(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()))
             .Returns("job-2");

        _sut.EnqueuePasswordResetEmail("to@test.com", "John", "https://reset", "en-US");

        _jobs.Verify(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()), Times.Once);
    }

    [Fact]
    public void EnqueueEmailConfirmationEmail_EnqueuesOnBackgroundJobService()
    {
        _jobs.Setup(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()))
             .Returns("job-3");

        _sut.EnqueueEmailConfirmationEmail("to@test.com", "John", "https://confirm", "es");

        _jobs.Verify(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()), Times.Once);
    }

    [Fact]
    public void EnqueueGenericEmail_EnqueuesOnBackgroundJobService()
    {
        _jobs.Setup(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()))
             .Returns("job-4");

        _sut.EnqueueGenericEmail("to@test.com", "Subject", "Title", "Body", "es");

        _jobs.Verify(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()), Times.Once);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~EmailSendJobTests|FullyQualifiedName~EmailJobServiceTests"
```

Expected: compilation error — `EmailSendJob` and `EmailJobService` do not exist yet.

- [ ] **Step 3: Implement EmailSendJob**

Create `src/MSG.BlazorApp.Infrastructure/Email/EmailSendJob.cs`:
```csharp
using Hangfire;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Models.Email;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Email;

public class EmailSendJob
{
    private readonly IEmailProvider _provider;
    private readonly IEmailTemplateService _templates;
    private readonly IOptions<EmailSettings> _emailSettings;
    private readonly ILogger<EmailSendJob> _logger;

    private static readonly Dictionary<string, string> WelcomeSubjects = new()
    {
        ["es"] = "Bienvenido",
        ["en-US"] = "Welcome",
    };

    private static readonly Dictionary<string, string> PasswordResetSubjects = new()
    {
        ["es"] = "Restablecer contraseña",
        ["en-US"] = "Reset your password",
    };

    private static readonly Dictionary<string, string> EmailConfirmationSubjects = new()
    {
        ["es"] = "Confirma tu correo electrónico",
        ["en-US"] = "Confirm your email",
    };

    public EmailSendJob(
        IEmailProvider provider,
        IEmailTemplateService templates,
        IOptions<EmailSettings> emailSettings,
        ILogger<EmailSendJob> logger)
    {
        _provider = provider;
        _templates = templates;
        _emailSettings = emailSettings;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendWelcomeEmailAsync(string to, string displayName, string culture, CancellationToken ct)
    {
        var loginUrl = $"{_emailSettings.Value.AppBaseUrl}/login";
        var model = new WelcomeEmailModel(displayName, "MSG Admin", loginUrl);
        var html = await _templates.RenderAsync("welcome", model, culture);
        var subject = WelcomeSubjects.GetValueOrDefault(culture, WelcomeSubjects["es"]);
        await _provider.SendAsync(to, subject, html, ct);
        _logger.LogInformation("Welcome email sent to {To}", to);
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendPasswordResetEmailAsync(string to, string displayName, string resetLink, string culture, CancellationToken ct)
    {
        var model = new PasswordResetEmailModel(displayName, resetLink, 60, "MSG Admin");
        var html = await _templates.RenderAsync("password-reset", model, culture);
        var subject = PasswordResetSubjects.GetValueOrDefault(culture, PasswordResetSubjects["es"]);
        await _provider.SendAsync(to, subject, html, ct);
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendEmailConfirmationEmailAsync(string to, string displayName, string confirmLink, string culture, CancellationToken ct)
    {
        var model = new EmailConfirmationEmailModel(displayName, confirmLink, "MSG Admin");
        var html = await _templates.RenderAsync("email-confirmation", model, culture);
        var subject = EmailConfirmationSubjects.GetValueOrDefault(culture, EmailConfirmationSubjects["es"]);
        await _provider.SendAsync(to, subject, html, ct);
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task SendGenericEmailAsync(string to, string subject, string title, string body, string culture, CancellationToken ct)
    {
        var model = new GenericEmailModel(title, body, "MSG Admin");
        var html = await _templates.RenderAsync("generic", model, culture);
        await _provider.SendAsync(to, subject, html, ct);
    }
}
```

- [ ] **Step 4: Implement EmailJobService**

Create `src/MSG.BlazorApp.Infrastructure/Email/EmailJobService.cs`:
```csharp
using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Email;

public class EmailJobService : IEmailJobService
{
    private readonly IBackgroundJobService _jobs;

    public EmailJobService(IBackgroundJobService jobs)
    {
        _jobs = jobs;
    }

    public void EnqueueWelcomeEmail(string to, string displayName, string culture)
        => _jobs.Enqueue<EmailSendJob>(x => x.SendWelcomeEmailAsync(to, displayName, culture, CancellationToken.None));

    public void EnqueuePasswordResetEmail(string to, string displayName, string resetLink, string culture)
        => _jobs.Enqueue<EmailSendJob>(x => x.SendPasswordResetEmailAsync(to, displayName, resetLink, culture, CancellationToken.None));

    public void EnqueueEmailConfirmationEmail(string to, string displayName, string confirmLink, string culture)
        => _jobs.Enqueue<EmailSendJob>(x => x.SendEmailConfirmationEmailAsync(to, displayName, confirmLink, culture, CancellationToken.None));

    public void EnqueueGenericEmail(string to, string subject, string title, string body, string culture)
        => _jobs.Enqueue<EmailSendJob>(x => x.SendGenericEmailAsync(to, subject, title, body, culture, CancellationToken.None));
}
```

- [ ] **Step 5: Run tests to verify they pass**

```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~EmailSendJobTests|FullyQualifiedName~EmailJobServiceTests"
```

Expected: 7 tests pass (3 EmailSendJob + 4 EmailJobService).

- [ ] **Step 6: Run full suite**

```
dotnet test MSG.BlazorApp.slnx
```

Expected: all tests pass.

- [ ] **Step 7: Commit**

```
git add src/MSG.BlazorApp.Infrastructure/Email/EmailSendJob.cs
git add src/MSG.BlazorApp.Infrastructure/Email/EmailJobService.cs
git add tests/MSG.BlazorApp.Tests/Email/EmailSendJobTests.cs
git add tests/MSG.BlazorApp.Tests/Email/EmailJobServiceTests.cs
git commit -m "feat(email): add EmailSendJob (Hangfire job) and EmailJobService (typed enqueue wrapper)"
```

---

### Task 6: DI wiring — register all email services

Wire all new email services into the DI container in `InfrastructureServiceExtensions`. This makes the full system runnable end-to-end.

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`

**Interfaces:**
- Consumes: `EmailSettings`, `SmtpSettings`, `SendGridSettings` (Task 1), `FluidEmailTemplateService` (Task 3), `SmtpEmailProvider`, `SendGridEmailProvider` (Task 4), `EmailSendJob`, `EmailJobService` (Task 5)
- Produces: all interfaces registered in DI; app starts and `/jobs` dashboard accessible

- [ ] **Step 1: Add using directives at top of InfrastructureServiceExtensions.cs**

At the top of `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, add:
```csharp
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Infrastructure.Email;
using MSG.BlazorApp.Infrastructure.Settings;
using SendGrid;
```

- [ ] **Step 2: Register settings, template service, providers, and job service**

In the `AddInfrastructureServices` method, add the following block **after** the existing Hangfire registration and **before** the `services.AddScoped<IBackgroundJobService, HangfireBackgroundJobService>()` line:

```csharp
// Email settings
services.Configure<EmailSettings>(configuration.GetSection("Email"));
services.Configure<SmtpSettings>(configuration.GetSection("Smtp"));
services.Configure<SendGridSettings>(configuration.GetSection("SendGrid"));

// Template service (singleton — caches parsed templates across requests)
services.AddSingleton<IEmailTemplateService, FluidEmailTemplateService>();

// Provider — config-driven switch
var emailProvider = configuration.GetValue<string>("Email:Provider") ?? "Smtp";
if (emailProvider.Equals("SendGrid", StringComparison.OrdinalIgnoreCase))
{
    services.AddSingleton<ISendGridClient>(sp =>
        new SendGridClient(sp.GetRequiredService<IOptions<SendGridSettings>>().Value.ApiKey));
    services.AddScoped<IEmailProvider, SendGridEmailProvider>();
}
else
{
    services.AddScoped<IEmailProvider, SmtpEmailProvider>();
}

// Job service (scoped) + job class (transient — Hangfire resolves fresh per execution)
services.AddScoped<IEmailJobService, EmailJobService>();
services.AddTransient<EmailSendJob>();
```

- [ ] **Step 3: Build**

```
dotnet build MSG.BlazorApp.slnx
```

Expected: build succeeds with no errors.

- [ ] **Step 4: Run full test suite**

```
dotnet test MSG.BlazorApp.slnx
```

Expected: all tests pass.

- [ ] **Step 5: Commit**

```
git add src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs
git commit -m "feat(email): wire email services into DI — Fluid templates, SMTP/SendGrid providers, EmailJobService"
```
