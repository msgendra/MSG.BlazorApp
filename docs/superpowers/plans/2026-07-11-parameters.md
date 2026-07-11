# System Parameters (Email Settings) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a DB-backed, cached, `Parameter` entity storing Email Settings (From address/name, SMTP, SendGrid), editable from a new `/admin/parameters` page, with secrets encrypted at rest and email sending rewired to use these live settings with automatic SMTP/SendGrid provider selection.

**Architecture:** A generic `Parameter` entity (`GroupKey` + JSON) stores settings groups; `ParameterService` reads/writes it through `HybridCache` (30-day expiration, tag-invalidated on save) and `IDataProtector` (encrypts `Smtp.Password`/`SendGrid.ApiKey` only). `EmailProviderRouter` replaces the old config-driven provider switch, picking SendGrid when an API key is present and SMTP otherwise, using keyed DI (`IEmailSender` "Smtp"/"SendGrid") so both are trivially mockable.

**Tech Stack:** .NET 10, EF Core (PostgreSQL/Npgsql, `jsonb`), `Microsoft.Extensions.Caching.Hybrid` (`HybridCache`), ASP.NET Core Data Protection, `IHttpClientFactory`, FluentValidation, MudBlazor, xUnit/Moq/FluentAssertions.

## Global Constraints

- Clean Architecture layering: `Domain ← Contracts ← Application ← Infrastructure ← Web`. Never reference an outer layer from an inner one.
- All service methods return `ServiceResult`/`ServiceResult<T>` — never throw to the UI layer. Rethrow `OperationCanceledException`.
- Services use `IDbContextFactory<AppDbContext>`, one context per method call (Blazor Server circuit concurrency rule).
- List/read-only queries use `.AsNoTracking()`.
- Code-behind pattern: `.razor` has directives/markup only, `.razor.cs` partial class has `[Inject]`, fields, handlers. No `@code` blocks.
- All user-facing strings go through the shared resx (`IStringLocalizer<SharedResource>`), keys added to **both** `SharedResource.resx` (es, default) and `SharedResource.en-US.resx`.
- After this feature is complete: `dotnet build MSG.BlazorApp.slnx` and `dotnet test MSG.BlazorApp.slnx` must both be run and their results reported.
- Branch: work happens on `feature/parameters` (already checked out). Never commit to `master`.
- Design spec: `docs/superpowers/specs/2026-07-11-parameters-design.md` — this plan implements it, with two small deviations noted inline in Tasks 2 and 8 (DTO project placement, and `IEmailSender` keyed-DI extraction for testability) that keep intent but fit the codebase's actual conventions better than the spec's literal wording.

---

### Task 1: `Parameter` domain entity + EF configuration + migration

**Files:**
- Create: `src/MSG.BlazorApp.Domain/Entities/Parameter.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`
- Create (generated): `src/MSG.BlazorApp.Infrastructure/Migrations/*_AddParameters.cs`

**Interfaces:**
- Produces: `Parameter` entity (`Id`, `GroupKey`, `JsonValue`, plus `AuditableEntity` audit fields), `AppDbContext.Parameters` `DbSet<Parameter>`.

- [ ] **Step 1: Create the entity**

```csharp
// src/MSG.BlazorApp.Domain/Entities/Parameter.cs
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class Parameter : AuditableEntity
{
    public int Id { get; set; }
    public string GroupKey { get; set; } = string.Empty;
    public string JsonValue { get; set; } = string.Empty;
}
```

- [ ] **Step 2: Register the `DbSet` and EF configuration**

In `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`, add to the `DbSet` block (after `public DbSet<City> Cities => Set<City>();`):

```csharp
    public DbSet<Parameter> Parameters => Set<Parameter>();
```

Add to `OnModelCreating`, after the `City` entity block and before the `foreach (var entityType in builder.Model.GetEntityTypes())` loop:

```csharp
        builder.Entity<Parameter>(e =>
        {
            e.ToTable("Parameters");
            e.Property(p => p.GroupKey).HasMaxLength(100).IsRequired();
            e.Property(p => p.JsonValue).HasColumnType("jsonb").IsRequired();
            e.HasIndex(p => p.GroupKey).IsUnique();
        });
```

- [ ] **Step 3: Build to verify no compile errors**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Generate and inspect the migration**

Run: `dotnet ef migrations add AddParameters --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`
Expected: A new file `src/MSG.BlazorApp.Infrastructure/Migrations/<timestamp>_AddParameters.cs` is created, `Up()` contains `migrationBuilder.CreateTable(name: "Parameters", ...)` with a unique index on `GroupKey`, and no unrelated model changes appear in the generated migration (if EF also picks up unrelated pending model changes, stop and investigate before continuing — do not apply an unexpected migration).

- [ ] **Step 5: Apply the migration to the local dev database**

Run: `dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`
Expected: `Applying migration '<timestamp>_AddParameters'.` then `Done.`

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Domain/Entities/Parameter.cs src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs src/MSG.BlazorApp.Infrastructure/Migrations/
git commit -m "feat: add Parameter entity and EF migration"
```

---

### Task 2: Contracts DTOs for Email Settings

**Deviation from spec:** the design doc placed these under `Application/Models/Parameters`. This codebase's actual convention (`UpdateProfileRequest`, `CreateCurrencyRequest`, etc.) is that any DTO carrying `[Display(Name=...)]` attributes for FluentValidation lives in `Contracts`, not `Application/Models` (which is reserved for internal, non-validated view-models like the email template models). Since `EmailSettingsDto` is both the persisted-JSON shape *and* the validated admin-form request, it belongs in `Contracts/Parameters/` — this keeps the FluentValidation `DisplayNameResolver` wiring (already global in `Program.cs`) working exactly like every other validated request in the app.

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/Parameters/EmailSettingsDto.cs`

**Interfaces:**
- Produces: `EmailSettingsDto`, `SmtpSettingsDto`, `SendGridSettingsDto` — consumed by `IParameterService`, `EmailSettingsDtoValidator`, `SmtpEmailProvider`, `SendGridEmailProvider`, `EmailProviderRouter`, and the `/admin/parameters` page.

- [ ] **Step 1: Create the DTOs**

```csharp
// src/MSG.BlazorApp.Contracts/Parameters/EmailSettingsDto.cs
using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Parameters;

public class EmailSettingsDto
{
    [Display(Name = "Parameters.FromAddress")]
    public string FromAddress { get; set; } = string.Empty;

    [Display(Name = "Parameters.FromName")]
    public string FromName { get; set; } = string.Empty;

    public SmtpSettingsDto Smtp { get; set; } = new();

    public SendGridSettingsDto SendGrid { get; set; } = new();
}

public class SmtpSettingsDto
{
    [Display(Name = "Parameters.SmtpHost")]
    public string Host { get; set; } = string.Empty;

    [Display(Name = "Parameters.SmtpPort")]
    public int Port { get; set; } = 587;

    public bool UseSsl { get; set; } = true;

    [Display(Name = "Parameters.SmtpUsername")]
    public string Username { get; set; } = string.Empty;

    [Display(Name = "Parameters.SmtpPassword")]
    public string Password { get; set; } = string.Empty;
}

public class SendGridSettingsDto
{
    [Display(Name = "Parameters.SendGridApiKey")]
    public string ApiKey { get; set; } = string.Empty;
}
```

- [ ] **Step 2: Build to verify no compile errors**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeded, 0 errors.

- [ ] **Step 3: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Parameters/EmailSettingsDto.cs
git commit -m "feat: add EmailSettingsDto contracts"
```

---

### Task 3: HybridCache + IHttpClientFactory registration

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`

**Interfaces:**
- Produces: `HybridCache` and `IHttpClientFactory` available for DI throughout `Infrastructure`.

- [ ] **Step 1: Add the HybridCache package**

Run: `dotnet add src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj package Microsoft.Extensions.Caching.Hybrid`
Expected: `info : PackageReference for package 'Microsoft.Extensions.Caching.Hybrid' version '...' added to file '...MSG.BlazorApp.Infrastructure.csproj'.` — note the resolved version that lands in the csproj.

- [ ] **Step 2: Register HybridCache and HttpClientFactory**

In `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, add `using Microsoft.Extensions.Caching.Hybrid;` to the usings, then insert immediately after the `services.AddHangfireServer(...)` block (before the `// Email settings` comment):

```csharp
        services.AddHttpClient();
        services.AddHybridCache(options =>
        {
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromDays(30),
                LocalCacheExpiration = TimeSpan.FromDays(30)
            };
        });
```

- [ ] **Step 3: Build to verify no compile errors**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs
git commit -m "feat: register HybridCache and IHttpClientFactory"
```

---

### Task 4: `IParameterService` + `ParameterService` + tests

**Files:**
- Create: `src/MSG.BlazorApp.Application/Interfaces/IParameterService.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Services/ParameterService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Test: `tests/MSG.BlazorApp.Tests/Services/ParameterServiceTests.cs`

**Interfaces:**
- Consumes: `Parameter` entity + `AppDbContext.Parameters` (Task 1), `EmailSettingsDto`/`SmtpSettingsDto`/`SendGridSettingsDto` (Task 2), `HybridCache` (Task 3).
- Produces: `IParameterService.GetEmailSettingsAsync(CancellationToken) : Task<ServiceResult<EmailSettingsDto>>`, `IParameterService.UpdateEmailSettingsAsync(EmailSettingsDto, CancellationToken) : Task<ServiceResult>` — consumed by `EmailProviderRouter` (Task 8) and the `/admin/parameters` page (Task 9).

- [ ] **Step 1: Create the interface**

```csharp
// src/MSG.BlazorApp.Application/Interfaces/IParameterService.cs
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IParameterService
{
    Task<ServiceResult<EmailSettingsDto>> GetEmailSettingsAsync(CancellationToken ct = default);
    Task<ServiceResult> UpdateEmailSettingsAsync(EmailSettingsDto dto, CancellationToken ct = default);
}
```

- [ ] **Step 2: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Services/ParameterServiceTests.cs
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class ParameterServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ParameterService _sut;
    private readonly HybridCache _cache;

    public ParameterServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);

        var cacheServices = new ServiceCollection();
        cacheServices.AddHybridCache();
        _cache = cacheServices.BuildServiceProvider().GetRequiredService<HybridCache>();

        var dataProtectionProvider = new EphemeralDataProtectionProvider();

        _sut = new ParameterService(
            new TestDbContextFactory(options, currentUser.Object),
            _cache,
            dataProtectionProvider);
    }

    public void Dispose() => _db.Dispose();

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }

    private static EmailSettingsDto SampleSettings() => new()
    {
        FromAddress = "noreply@test.com",
        FromName = "Test App",
        Smtp = new SmtpSettingsDto
        {
            Host = "smtp.test.com",
            Port = 587,
            UseSsl = true,
            Username = "smtp-user",
            Password = "super-secret-password"
        },
        SendGrid = new SendGridSettingsDto { ApiKey = "SG.super-secret-key" }
    };

    [Fact]
    public async Task GetEmailSettingsAsync_ReturnsDefaultEmpty_WhenNoRowExists()
    {
        var result = await _sut.GetEmailSettingsAsync();

        result.Success.Should().BeTrue();
        result.Data!.FromAddress.Should().BeEmpty();
        result.Data.Smtp.Host.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateEmailSettingsAsync_CreatesRow_OnFirstSave()
    {
        var updateResult = await _sut.UpdateEmailSettingsAsync(SampleSettings());
        updateResult.Success.Should().BeTrue();

        var getResult = await _sut.GetEmailSettingsAsync();
        getResult.Data!.FromAddress.Should().Be("noreply@test.com");
        getResult.Data.Smtp.Password.Should().Be("super-secret-password");
        getResult.Data.SendGrid.ApiKey.Should().Be("SG.super-secret-key");

        (await _db.Parameters.AsNoTracking().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task UpdateEmailSettingsAsync_EncryptsSecretsAtRest()
    {
        await _sut.UpdateEmailSettingsAsync(SampleSettings());

        var stored = await _db.Parameters.AsNoTracking().FirstAsync(p => p.GroupKey == "EmailSettings");

        stored.JsonValue.Should().NotContain("super-secret-password");
        stored.JsonValue.Should().NotContain("SG.super-secret-key");
        stored.JsonValue.Should().Contain("smtp-user"); // non-secret field stays plaintext
    }

    [Fact]
    public async Task GetEmailSettingsAsync_ReturnsCachedValue_WhenDbChangedDirectly()
    {
        await _sut.UpdateEmailSettingsAsync(SampleSettings());
        await _sut.GetEmailSettingsAsync(); // populate cache

        var row = await _db.Parameters.FirstAsync(p => p.GroupKey == "EmailSettings");
        row.JsonValue = row.JsonValue.Replace("smtp-user", "tampered-directly");
        await _db.SaveChangesAsync();

        var result = await _sut.GetEmailSettingsAsync();

        result.Data!.Smtp.Username.Should().Be("smtp-user"); // stale cached value, not the direct DB edit
    }

    [Fact]
    public async Task UpdateEmailSettingsAsync_InvalidatesCache_SoNextGetReflectsChange()
    {
        await _sut.UpdateEmailSettingsAsync(SampleSettings());
        await _sut.GetEmailSettingsAsync(); // populate cache

        var updated = SampleSettings();
        updated.Smtp.Username = "new-user";
        await _sut.UpdateEmailSettingsAsync(updated);

        var result = await _sut.GetEmailSettingsAsync();

        result.Data!.Smtp.Username.Should().Be("new-user");
    }
}
```

- [ ] **Step 3: Run tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~ParameterServiceTests`
Expected: FAIL to compile — `ParameterService` doesn't exist yet (`ICurrentUserService` already exists from other services, so that part resolves fine).

- [ ] **Step 4: Implement `ParameterService`**

```csharp
// src/MSG.BlazorApp.Infrastructure/Services/ParameterService.cs
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ParameterService : IParameterService
{
    private const string EmailSettingsGroupKey = "EmailSettings";
    private const string EmailSettingsCacheKey = "parameters:EmailSettings";

    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly HybridCache _cache;
    private readonly IDataProtector _protector;

    public ParameterService(
        IDbContextFactory<AppDbContext> dbFactory,
        HybridCache cache,
        IDataProtectionProvider dataProtectionProvider)
    {
        _dbFactory = dbFactory;
        _cache = cache;
        _protector = dataProtectionProvider.CreateProtector("MSG.BlazorApp.Parameters.EmailSettings");
    }

    public async Task<ServiceResult<EmailSettingsDto>> GetEmailSettingsAsync(CancellationToken ct = default)
    {
        try
        {
            var dto = await _cache.GetOrCreateAsync(
                EmailSettingsCacheKey,
                async token => await LoadAndDecryptAsync(token),
                tags: ["parameters", EmailSettingsCacheKey],
                cancellationToken: ct);

            return ServiceResult<EmailSettingsDto>.Ok(dto);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult<EmailSettingsDto>.Fail(ex.Message); }
    }

    public async Task<ServiceResult> UpdateEmailSettingsAsync(EmailSettingsDto dto, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var encrypted = new EmailSettingsDto
            {
                FromAddress = dto.FromAddress,
                FromName = dto.FromName,
                Smtp = new SmtpSettingsDto
                {
                    Host = dto.Smtp.Host,
                    Port = dto.Smtp.Port,
                    UseSsl = dto.Smtp.UseSsl,
                    Username = dto.Smtp.Username,
                    Password = Protect(dto.Smtp.Password)
                },
                SendGrid = new SendGridSettingsDto { ApiKey = Protect(dto.SendGrid.ApiKey) }
            };

            var json = JsonSerializer.Serialize(encrypted);

            var parameter = await db.Parameters.FirstOrDefaultAsync(p => p.GroupKey == EmailSettingsGroupKey, ct);
            if (parameter is null)
            {
                parameter = new Parameter { GroupKey = EmailSettingsGroupKey, JsonValue = json };
                db.Parameters.Add(parameter);
            }
            else
            {
                parameter.JsonValue = json;
            }

            await db.SaveChangesAsync(ct);
            await _cache.RemoveByTagAsync(EmailSettingsCacheKey, ct);

            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceResult.Fail(ex.Message); }
    }

    private async Task<EmailSettingsDto> LoadAndDecryptAsync(CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var parameter = await db.Parameters.AsNoTracking()
            .FirstOrDefaultAsync(p => p.GroupKey == EmailSettingsGroupKey, ct);

        if (parameter is null) return new EmailSettingsDto();

        var dto = JsonSerializer.Deserialize<EmailSettingsDto>(parameter.JsonValue) ?? new EmailSettingsDto();

        return new EmailSettingsDto
        {
            FromAddress = dto.FromAddress,
            FromName = dto.FromName,
            Smtp = new SmtpSettingsDto
            {
                Host = dto.Smtp.Host,
                Port = dto.Smtp.Port,
                UseSsl = dto.Smtp.UseSsl,
                Username = dto.Smtp.Username,
                Password = Unprotect(dto.Smtp.Password)
            },
            SendGrid = new SendGridSettingsDto { ApiKey = Unprotect(dto.SendGrid.ApiKey) }
        };
    }

    private string Protect(string value) => string.IsNullOrEmpty(value) ? value : _protector.Protect(value);
    private string Unprotect(string value) => string.IsNullOrEmpty(value) ? value : _protector.Unprotect(value);
}
```

- [ ] **Step 5: Register `IParameterService` in DI**

In `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, add near the other `AddScoped` service registrations (after `services.AddScoped<IPermissionService, PermissionService>();`):

```csharp
        services.AddScoped<IParameterService, ParameterService>();
```

- [ ] **Step 6: Run tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~ParameterServiceTests`
Expected: PASS — 5 tests passed.

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Application/Interfaces/IParameterService.cs src/MSG.BlazorApp.Infrastructure/Services/ParameterService.cs src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs tests/MSG.BlazorApp.Tests/Services/ParameterServiceTests.cs
git commit -m "feat: add ParameterService with encrypted, cached Email Settings"
```

---

### Task 5: `EmailSettingsDtoValidator` + tests

**Files:**
- Create: `src/MSG.BlazorApp.Application/Validators/EmailSettingsDtoValidator.cs`
- Test: `tests/MSG.BlazorApp.Tests/Validators/EmailSettingsDtoValidatorTests.cs`

**Interfaces:**
- Consumes: `EmailSettingsDto` (Task 2).
- Produces: `EmailSettingsDtoValidator` — resolved automatically by `AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>()`, used by `<FluentValidationValidator />` on the `/admin/parameters` page (Task 9).

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/MSG.BlazorApp.Tests/Validators/EmailSettingsDtoValidatorTests.cs
using FluentAssertions;
using FluentValidation.TestHelper;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Tests.Validators;

public class EmailSettingsDtoValidatorTests
{
    private readonly EmailSettingsDtoValidator _validator = new();

    [Fact]
    public void EmptyDto_IsValid()
    {
        var result = _validator.TestValidate(new EmailSettingsDto());
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void InvalidFromAddress_FailsValidation()
    {
        var result = _validator.TestValidate(new EmailSettingsDto { FromAddress = "not-an-email" });
        result.ShouldHaveValidationErrorFor(x => x.FromAddress);
    }

    [Fact]
    public void PortOutOfRange_FailsValidation()
    {
        var result = _validator.TestValidate(new EmailSettingsDto { Smtp = new SmtpSettingsDto { Port = 70000 } });
        result.ShouldHaveValidationErrorFor(x => x.Smtp.Port);
    }

    [Fact]
    public void SmtpUsernameSet_WithoutHost_FailsValidation()
    {
        var result = _validator.TestValidate(new EmailSettingsDto
        {
            Smtp = new SmtpSettingsDto { Username = "someone" }
        });
        result.ShouldHaveValidationErrorFor(x => x.Smtp.Host);
    }

    [Fact]
    public void SmtpHostProvided_WithUsername_IsValid()
    {
        var result = _validator.TestValidate(new EmailSettingsDto
        {
            Smtp = new SmtpSettingsDto { Host = "smtp.test.com", Username = "someone" }
        });
        result.ShouldNotHaveValidationErrorFor(x => x.Smtp.Host);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~EmailSettingsDtoValidatorTests`
Expected: FAIL to compile — `EmailSettingsDtoValidator` doesn't exist yet.

- [ ] **Step 3: Implement the validator**

```csharp
// src/MSG.BlazorApp.Application/Validators/EmailSettingsDtoValidator.cs
using FluentValidation;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Application.Validators;

public class EmailSettingsDtoValidator : AbstractValidator<EmailSettingsDto>
{
    public EmailSettingsDtoValidator()
    {
        RuleFor(x => x.FromAddress)
            .EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.FromAddress));

        RuleFor(x => x.Smtp.Port)
            .InclusiveBetween(1, 65535);

        RuleFor(x => x.Smtp.Host)
            .NotEmpty()
            .When(x => !string.IsNullOrWhiteSpace(x.Smtp.Username) || !string.IsNullOrWhiteSpace(x.Smtp.Password));
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~EmailSettingsDtoValidatorTests`
Expected: PASS — 5 tests passed.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Application/Validators/EmailSettingsDtoValidator.cs tests/MSG.BlazorApp.Tests/Validators/EmailSettingsDtoValidatorTests.cs
git commit -m "feat: add EmailSettingsDto validator"
```

---

### Task 6: `IEmailSender` interface + rewire `SmtpEmailProvider`

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Email/IEmailSender.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Email/SmtpEmailProvider.cs`

**Interfaces:**
- Consumes: `EmailSettingsDto` (Task 2).
- Produces: `IEmailSender.SendAsync(EmailSettingsDto, string, string, string, CancellationToken)` — implemented here by `SmtpEmailProvider`, and by `SendGridEmailProvider` in Task 7. Consumed by `EmailProviderRouter` (Task 8).

**Why an interface here instead of the spec's plain classes:** the design doc described `SmtpEmailProvider`/`SendGridEmailProvider` as plain classes referenced directly by `EmailProviderRouter`. That makes the router untestable with Moq (concrete classes, non-virtual methods, no interface). Extracting this small `IEmailSender` interface — implemented by both providers, exactly the same method both already have — lets Task 8 use keyed DI (`AddKeyedScoped`, built into .NET 8+, no new package) so the router can ask for "the Smtp one" and "the SendGrid one" by key while depending only on the interface. Trivially mockable, and the two concrete provider classes are otherwise exactly as designed in the spec.

No new unit test in this task: `SmtpEmailProvider` connects to a real SMTP server via MailKit and was never unit-testable in this codebase (no `SmtpEmailProviderTests.cs` exists today, and `docs/superpowers/specs/2026-06-27-email-design.md` §7 explicitly classifies it as "Integration, skipped in CI"). This task only changes its parameter source; behavior is otherwise identical, and correctness is covered by the build plus `EmailProviderRouterTests` in Task 8 (which verifies the router calls this method with the right arguments via a mocked `IEmailSender`).

- [ ] **Step 1: Create the `IEmailSender` interface**

```csharp
// src/MSG.BlazorApp.Infrastructure/Email/IEmailSender.cs
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Infrastructure.Email;

public interface IEmailSender
{
    Task SendAsync(EmailSettingsDto settings, string to, string subject, string htmlBody, CancellationToken ct = default);
}
```

- [ ] **Step 2: Rewrite `SmtpEmailProvider` to take settings as a parameter**

```csharp
// src/MSG.BlazorApp.Infrastructure/Email/SmtpEmailProvider.cs
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Infrastructure.Email;

public class SmtpEmailProvider : IEmailSender
{
    public async Task SendAsync(EmailSettingsDto settings, string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var smtp = settings.Smtp;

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
        if (!string.IsNullOrEmpty(smtp.Username) && !string.IsNullOrEmpty(smtp.Password))
            await client.AuthenticateAsync(smtp.Username, smtp.Password, ct);
        await client.SendAsync(message, ct);
        await client.DisconnectAsync(quit: true, ct);
    }
}
```

- [ ] **Step 3: Build to verify no compile errors**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeded, 0 errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Email/IEmailSender.cs src/MSG.BlazorApp.Infrastructure/Email/SmtpEmailProvider.cs
git commit -m "refactor: extract IEmailSender, SmtpEmailProvider takes EmailSettingsDto as a parameter"
```

---

### Task 7: Rewire `SendGridEmailProvider` to use `IHttpClientFactory` + tests

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Email/SendGridEmailProvider.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Email/SendGridEmailProviderTests.cs` (full rewrite)

**Interfaces:**
- Consumes: `EmailSettingsDto` (Task 2), `IEmailSender` (Task 6).
- Produces: `SendGridEmailProvider.SendAsync(EmailSettingsDto settings, string to, string subject, string htmlBody, CancellationToken ct = default)`.

**Why `IHttpClientFactory` here:** confirmed via Context7 (`/sendgrid/sendgrid-csharp`) that `SendGridClient` has a constructor overload accepting an external `HttpClient`, specifically for reuse. Building a fresh `SendGridClient` wrapper per send is cheap, but letting it create its own internal `HttpClient` per send (the old singleton-with-baked-key approach couldn't do this safely once the key becomes editable) risks socket exhaustion under load — confirmed via Context7 (`/dotnet/aspnetcore.docs`) as the classic `new HttpClient()`-per-request antipattern. The factory-backed client is reused; only the API key varies per call.

- [ ] **Step 1: Write the failing tests (full rewrite of the existing file)**

```csharp
// tests/MSG.BlazorApp.Tests/Email/SendGridEmailProviderTests.cs
using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Infrastructure.Email;

namespace MSG.BlazorApp.Tests.Email;

public class SendGridEmailProviderTests
{
    private static (SendGridEmailProvider sut, Mock<HttpMessageHandler> handler) CreateSut(HttpStatusCode statusCode)
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(statusCode) { Content = new StringContent(string.Empty) });

        var httpClient = new HttpClient(handler.Object);
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient("SendGrid")).Returns(httpClient);

        var sut = new SendGridEmailProvider(factory.Object, NullLogger<SendGridEmailProvider>.Instance);
        return (sut, handler);
    }

    private static EmailSettingsDto Settings() => new()
    {
        FromAddress = "noreply@test.com",
        FromName = "Test App",
        SendGrid = new SendGridSettingsDto { ApiKey = "test-key" }
    };

    [Fact]
    public async Task SendAsync_SendsMessageViaHttpClient()
    {
        var (sut, handler) = CreateSut(HttpStatusCode.Accepted);

        await sut.SendAsync(Settings(), "to@test.com", "Test Subject", "<p>Hello</p>");

        handler.Protected().Verify(
            "SendAsync", Times.Once(),
            ItExpr.Is<HttpRequestMessage>(r => r.RequestUri!.ToString().Contains("mail/send")),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task SendAsync_ThrowsOnErrorStatusCode()
    {
        var (sut, _) = CreateSut(HttpStatusCode.BadRequest);

        var act = async () => await sut.SendAsync(Settings(), "to@test.com", "Test Subject", "<p>Hello</p>");

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~SendGridEmailProviderTests`
Expected: FAIL to compile — `SendGridEmailProvider` constructor doesn't accept `IHttpClientFactory` yet.

- [ ] **Step 3: Rewrite the provider**

```csharp
// src/MSG.BlazorApp.Infrastructure/Email/SendGridEmailProvider.cs
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Contracts.Parameters;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace MSG.BlazorApp.Infrastructure.Email;

public class SendGridEmailProvider : IEmailSender
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SendGridEmailProvider> _logger;

    public SendGridEmailProvider(IHttpClientFactory httpClientFactory, ILogger<SendGridEmailProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task SendAsync(EmailSettingsDto settings, string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var httpClient = _httpClientFactory.CreateClient("SendGrid");
        var client = new SendGridClient(httpClient, settings.SendGrid.ApiKey);

        var msg = new SendGridMessage
        {
            From = new EmailAddress(settings.FromAddress, settings.FromName),
            Subject = subject,
            HtmlContent = htmlBody,
            PlainTextContent = EmailHtmlHelper.StripHtmlTags(htmlBody),
        };
        msg.AddTo(new EmailAddress(to));

        var response = await client.SendEmailAsync(msg, ct).ConfigureAwait(false);

        if ((int)response.StatusCode >= 400)
        {
            var body = await response.Body.ReadAsStringAsync(ct).ConfigureAwait(false);
            _logger.LogError("SendGrid error {StatusCode} sending to {To}: {Body}", (int)response.StatusCode, to, body);
            throw new InvalidOperationException($"SendGrid returned {(int)response.StatusCode}: {body}");
        }
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~SendGridEmailProviderTests`
Expected: PASS — 2 tests passed.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Email/SendGridEmailProvider.cs tests/MSG.BlazorApp.Tests/Email/SendGridEmailProviderTests.cs
git commit -m "refactor: SendGridEmailProvider uses IHttpClientFactory and live settings"
```

---

### Task 8: `EmailProviderRouter` + DI rewiring + cleanup

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Email/EmailProviderRouter.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Settings/EmailSettings.cs`
- Delete: `src/MSG.BlazorApp.Infrastructure/Settings/SmtpSettings.cs`
- Delete: `src/MSG.BlazorApp.Infrastructure/Settings/SendGridSettings.cs`
- Modify: `src/MSG.BlazorApp.Web/appsettings.json`
- Test: `tests/MSG.BlazorApp.Tests/Email/EmailProviderRouterTests.cs`

**Interfaces:**
- Consumes: `IParameterService` (Task 4), `EmailSettingsDto` (Task 2), `IEmailSender` + `SmtpEmailProvider`/`SendGridEmailProvider` (Tasks 6–7).
- Produces: `EmailProviderRouter : IEmailProvider` — the only class registered as `IEmailProvider`, consumed unchanged by `EmailSendJob`.

- [ ] **Step 1: Write the failing test for the router**

```csharp
// tests/MSG.BlazorApp.Tests/Email/EmailProviderRouterTests.cs
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Parameters;
using MSG.BlazorApp.Infrastructure.Email;

namespace MSG.BlazorApp.Tests.Email;

public class EmailProviderRouterTests
{
    private readonly Mock<IParameterService> _parameterService = new();
    private readonly Mock<IEmailSender> _smtpSender = new();
    private readonly Mock<IEmailSender> _sendGridSender = new();
    private readonly EmailProviderRouter _sut;

    public EmailProviderRouterTests()
    {
        _sut = new EmailProviderRouter(_parameterService.Object, _smtpSender.Object, _sendGridSender.Object);
    }

    [Fact]
    public async Task SendAsync_RoutesToSendGrid_WhenApiKeyPresent()
    {
        var settings = new EmailSettingsDto { SendGrid = new SendGridSettingsDto { ApiKey = "key" } };
        _parameterService.Setup(s => s.GetEmailSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<EmailSettingsDto>.Ok(settings));

        await _sut.SendAsync("to@test.com", "Subject", "<p>Body</p>");

        _sendGridSender.Verify(s => s.SendAsync(settings, "to@test.com", "Subject", "<p>Body</p>", It.IsAny<CancellationToken>()), Times.Once);
        _smtpSender.Verify(s => s.SendAsync(It.IsAny<EmailSettingsDto>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SendAsync_RoutesToSmtp_WhenApiKeyEmpty()
    {
        var settings = new EmailSettingsDto { SendGrid = new SendGridSettingsDto { ApiKey = "" } };
        _parameterService.Setup(s => s.GetEmailSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<EmailSettingsDto>.Ok(settings));

        await _sut.SendAsync("to@test.com", "Subject", "<p>Body</p>");

        _smtpSender.Verify(s => s.SendAsync(settings, "to@test.com", "Subject", "<p>Body</p>", It.IsAny<CancellationToken>()), Times.Once);
        _sendGridSender.Verify(s => s.SendAsync(It.IsAny<EmailSettingsDto>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SendAsync_FallsBackToSmtpWithDefaultSettings_WhenParameterServiceFails()
    {
        _parameterService.Setup(s => s.GetEmailSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<EmailSettingsDto>.Fail("db down"));

        await _sut.SendAsync("to@test.com", "Subject", "<p>Body</p>");

        _smtpSender.Verify(s => s.SendAsync(
            It.Is<EmailSettingsDto>(d => d.SendGrid.ApiKey == string.Empty),
            "to@test.com", "Subject", "<p>Body</p>", It.IsAny<CancellationToken>()), Times.Once);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~EmailProviderRouterTests`
Expected: FAIL to compile — `EmailProviderRouter` doesn't exist yet.

- [ ] **Step 3: Implement `EmailProviderRouter`**

```csharp
// src/MSG.BlazorApp.Infrastructure/Email/EmailProviderRouter.cs
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Infrastructure.Email;

public class EmailProviderRouter : IEmailProvider
{
    private readonly IParameterService _parameterService;
    private readonly IEmailSender _smtpSender;
    private readonly IEmailSender _sendGridSender;

    public EmailProviderRouter(
        IParameterService parameterService,
        IEmailSender smtpSender,
        IEmailSender sendGridSender)
    {
        _parameterService = parameterService;
        _smtpSender = smtpSender;
        _sendGridSender = sendGridSender;
    }

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var result = await _parameterService.GetEmailSettingsAsync(ct);
        var settings = result.Success && result.Data is not null ? result.Data : new EmailSettingsDto();

        if (!string.IsNullOrWhiteSpace(settings.SendGrid.ApiKey))
            await _sendGridSender.SendAsync(settings, to, subject, htmlBody, ct);
        else
            await _smtpSender.SendAsync(settings, to, subject, htmlBody, ct);
    }
}
```

- [ ] **Step 4: Run the router tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~EmailProviderRouterTests`
Expected: PASS — 3 tests passed.

- [ ] **Step 5: Trim `EmailSettings`, delete the two settings classes**

```csharp
// src/MSG.BlazorApp.Infrastructure/Settings/EmailSettings.cs
namespace MSG.BlazorApp.Infrastructure.Settings;

public class EmailSettings
{
    public string TemplatesPath { get; set; } = "Templates";
    public string AppBaseUrl { get; set; } = string.Empty;
}
```

Delete `src/MSG.BlazorApp.Infrastructure/Settings/SmtpSettings.cs` and `src/MSG.BlazorApp.Infrastructure/Settings/SendGridSettings.cs`:

Run: `git rm src/MSG.BlazorApp.Infrastructure/Settings/SmtpSettings.cs src/MSG.BlazorApp.Infrastructure/Settings/SendGridSettings.cs`

- [ ] **Step 6: Update DI registration**

In `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, replace the entire block from `// Email settings` through the end of the provider-switch `if/else` (i.e. replace):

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
```

with:

```csharp
        // Email settings
        services.Configure<EmailSettings>(configuration.GetSection("Email"));

        // Template service (singleton — caches parsed templates across requests)
        services.AddSingleton<IEmailTemplateService, FluidEmailTemplateService>();

        // Provider — routed dynamically per send: SendGrid if an API key is configured, else SMTP
        services.AddKeyedScoped<IEmailSender, SmtpEmailProvider>("Smtp");
        services.AddKeyedScoped<IEmailSender, SendGridEmailProvider>("SendGrid");
        services.AddScoped<IEmailProvider>(sp => new EmailProviderRouter(
            sp.GetRequiredService<IParameterService>(),
            sp.GetRequiredKeyedService<IEmailSender>("Smtp"),
            sp.GetRequiredKeyedService<IEmailSender>("SendGrid")));
```

Remove the now-unused `using SendGrid;` and `using Microsoft.Extensions.Options;` usings from the top of the file only if nothing else in the file still uses them (check remaining usages first — `IOptions<T>` may still be referenced elsewhere in this file for other settings; if so, keep that using and only drop `using SendGrid;`).

- [ ] **Step 7: Update `appsettings.json`**

In `src/MSG.BlazorApp.Web/appsettings.json`, replace:

```json
  "Email": {
    "Provider": "Smtp",
    "FromAddress": "noreply@example.com",
    "FromName": "MSG Admin",
    "TemplatesPath": "Templates",
    "AppBaseUrl": "https://localhost:7138"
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
  },
```

with:

```json
  "Email": {
    "TemplatesPath": "Templates",
    "AppBaseUrl": "https://localhost:7138"
  },
```

(`FromAddress`/`FromName`/`Smtp`/`SendGrid` are now sourced from the database via the `/admin/parameters` page — an admin must save that page once to configure real email sending; until then, `EmailProviderRouter` falls back to empty settings and SMTP send attempts will fail, which is expected and visible via the Hangfire `/jobs` Failed queue like any other email send failure.)

- [ ] **Step 8: Build the full solution**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeded, 0 errors. (If `EmailSendJobTests.cs` or `EmailJobServiceTests.cs` fail to compile because they reference `IOptions<EmailSettings>` with removed properties, fix those references to use the trimmed `EmailSettings` — they should already only use `TemplatesPath`/`AppBaseUrl` since those tests don't touch SMTP/SendGrid fields; verify by reading the two files if the build fails here.)

- [ ] **Step 9: Run the full test suite**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass (0 failed).

- [ ] **Step 10: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Email/EmailProviderRouter.cs src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs src/MSG.BlazorApp.Infrastructure/Settings/EmailSettings.cs src/MSG.BlazorApp.Web/appsettings.json tests/MSG.BlazorApp.Tests/Email/EmailProviderRouterTests.cs
git add -u src/MSG.BlazorApp.Infrastructure/Settings/
git commit -m "feat: route email sending through EmailProviderRouter using live Parameters"
```

---

### Task 9: `/admin/parameters` page + nav entry + resx keys

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor.cs`
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Consumes: `IParameterService` (Task 4), `EmailSettingsDto` (Task 2), `EmailSettingsDtoValidator` (Task 5, resolved automatically by `<FluentValidationValidator />`).

- [ ] **Step 1: Add resx keys to `SharedResource.resx` (es, default)**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, insert immediately before the closing `</root>` tag (currently the last entry is `Validation.CityNameAlreadyExists` at line 1247):

```xml
  <data name="Nav.Parameters" xml:space="preserve">
    <value>Parámetros</value>
  </data>
  <data name="Parameters.Title" xml:space="preserve">
    <value>Parámetros del Sistema</value>
  </data>
  <data name="Parameters.EmailSettingsSection" xml:space="preserve">
    <value>Configuración de Correo</value>
  </data>
  <data name="Parameters.FromAddress" xml:space="preserve">
    <value>Dirección de remitente</value>
  </data>
  <data name="Parameters.FromName" xml:space="preserve">
    <value>Nombre de remitente</value>
  </data>
  <data name="Parameters.SmtpSection" xml:space="preserve">
    <value>SMTP</value>
  </data>
  <data name="Parameters.SmtpHost" xml:space="preserve">
    <value>Servidor</value>
  </data>
  <data name="Parameters.SmtpPort" xml:space="preserve">
    <value>Puerto</value>
  </data>
  <data name="Parameters.SmtpUseSsl" xml:space="preserve">
    <value>Usar SSL</value>
  </data>
  <data name="Parameters.SmtpUsername" xml:space="preserve">
    <value>Usuario</value>
  </data>
  <data name="Parameters.SmtpPassword" xml:space="preserve">
    <value>Contraseña</value>
  </data>
  <data name="Parameters.SendGridSection" xml:space="preserve">
    <value>SendGrid</value>
  </data>
  <data name="Parameters.SendGridApiKey" xml:space="preserve">
    <value>Clave de API</value>
  </data>
  <data name="Msg.ParametersSaved" xml:space="preserve">
    <value>Parámetros guardados correctamente.</value>
  </data>
  <data name="Msg.ParametersSaveFailed" xml:space="preserve">
    <value>No se pudieron guardar los parámetros.</value>
  </data>
  <data name="Msg.ParametersLoadFailed" xml:space="preserve">
    <value>No se pudieron cargar los parámetros.</value>
  </data>
```

- [ ] **Step 2: Add the same keys to `SharedResource.en-US.resx`**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, insert immediately before the closing `</root>` tag:

```xml
  <data name="Nav.Parameters" xml:space="preserve">
    <value>Parameters</value>
  </data>
  <data name="Parameters.Title" xml:space="preserve">
    <value>System Parameters</value>
  </data>
  <data name="Parameters.EmailSettingsSection" xml:space="preserve">
    <value>Email Settings</value>
  </data>
  <data name="Parameters.FromAddress" xml:space="preserve">
    <value>From address</value>
  </data>
  <data name="Parameters.FromName" xml:space="preserve">
    <value>From name</value>
  </data>
  <data name="Parameters.SmtpSection" xml:space="preserve">
    <value>SMTP</value>
  </data>
  <data name="Parameters.SmtpHost" xml:space="preserve">
    <value>Host</value>
  </data>
  <data name="Parameters.SmtpPort" xml:space="preserve">
    <value>Port</value>
  </data>
  <data name="Parameters.SmtpUseSsl" xml:space="preserve">
    <value>Use SSL</value>
  </data>
  <data name="Parameters.SmtpUsername" xml:space="preserve">
    <value>Username</value>
  </data>
  <data name="Parameters.SmtpPassword" xml:space="preserve">
    <value>Password</value>
  </data>
  <data name="Parameters.SendGridSection" xml:space="preserve">
    <value>SendGrid</value>
  </data>
  <data name="Parameters.SendGridApiKey" xml:space="preserve">
    <value>API Key</value>
  </data>
  <data name="Msg.ParametersSaved" xml:space="preserve">
    <value>Parameters saved successfully.</value>
  </data>
  <data name="Msg.ParametersSaveFailed" xml:space="preserve">
    <value>Failed to save parameters.</value>
  </data>
  <data name="Msg.ParametersLoadFailed" xml:space="preserve">
    <value>Failed to load parameters.</value>
  </data>
```

- [ ] **Step 3: Create the page markup**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor *@
@page "/admin/parameters"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Roles = "Admin")]

<AppPageTitle Title="@L["Parameters.Title"]" />

<MudText Typo="Typo.h4" Class="mb-4">@L["Parameters.Title"]</MudText>

@if (_loadError)
{
    <MudAlert Severity="Severity.Error" Class="mb-4">@L["Msg.ParametersLoadFailed"]</MudAlert>
}
else if (!_loaded)
{
    <MudProgressCircular Indeterminate="true" />
}
else
{
    <EditForm Model="_model" OnValidSubmit="HandleSave">
        <FluentValidationValidator />

        <MudCard Class="mb-4">
            <MudCardContent>
                <MudText Typo="Typo.h6" Class="mb-2">@L["Parameters.EmailSettingsSection"]</MudText>
                <MudGrid>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_model.FromAddress"
                                      Label="@L["Parameters.FromAddress"]" Variant="Variant.Outlined"
                                      For="@(() => _model.FromAddress)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_model.FromName"
                                      Label="@L["Parameters.FromName"]" Variant="Variant.Outlined"
                                      For="@(() => _model.FromName)" />
                    </MudItem>
                </MudGrid>
            </MudCardContent>
        </MudCard>

        <MudCard Class="mb-4">
            <MudCardContent>
                <MudText Typo="Typo.h6" Class="mb-2">@L["Parameters.SmtpSection"]</MudText>
                <MudGrid>
                    <MudItem xs="12" sm="8">
                        <MudTextField @bind-Value="_model.Smtp.Host"
                                      Label="@L["Parameters.SmtpHost"]" Variant="Variant.Outlined"
                                      For="@(() => _model.Smtp.Host)" />
                    </MudItem>
                    <MudItem xs="12" sm="4">
                        <MudNumericField @bind-Value="_model.Smtp.Port" T="int"
                                         Label="@L["Parameters.SmtpPort"]" Variant="Variant.Outlined"
                                         For="@(() => _model.Smtp.Port)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_model.Smtp.Username"
                                      Label="@L["Parameters.SmtpUsername"]" Variant="Variant.Outlined"
                                      For="@(() => _model.Smtp.Username)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_model.Smtp.Password"
                                      Label="@L["Parameters.SmtpPassword"]" InputType="InputType.Password"
                                      Variant="Variant.Outlined"
                                      For="@(() => _model.Smtp.Password)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudSwitch @bind-Value="_model.Smtp.UseSsl"
                                   Label="@L["Parameters.SmtpUseSsl"]" Color="Color.Primary" />
                    </MudItem>
                </MudGrid>
            </MudCardContent>
        </MudCard>

        <MudCard Class="mb-4">
            <MudCardContent>
                <MudText Typo="Typo.h6" Class="mb-2">@L["Parameters.SendGridSection"]</MudText>
                <MudGrid>
                    <MudItem xs="12">
                        <MudTextField @bind-Value="_model.SendGrid.ApiKey"
                                      Label="@L["Parameters.SendGridApiKey"]" InputType="InputType.Password"
                                      Variant="Variant.Outlined"
                                      For="@(() => _model.SendGrid.ApiKey)" />
                    </MudItem>
                </MudGrid>
            </MudCardContent>
        </MudCard>

        <MudButton ButtonType="ButtonType.Submit"
                   Variant="Variant.Filled" Color="Color.Primary"
                   Disabled="_saving">
            @(_saving ? L["Common.Saving"] : L["Common.SaveChanges"])
        </MudButton>
    </EditForm>
}
```

- [ ] **Step 4: Create the code-behind**

```csharp
// src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/Parameters.razor.cs
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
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
}
```

- [ ] **Step 5: Add the nav entry**

In `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`, inside the `<AuthorizeView Policy="Permission:Users.View">` → `<MudNavGroup Title="@L["Nav.Settings"]" ...>` block, add immediately after the closing `</AuthorizeView>` of the `adminCtx` block (i.e. right after the `/admin/permissions` `MudNavLink` and its enclosing `AuthorizeView Roles="Admin"` closes):

```razor
            <AuthorizeView Roles="Admin" Context="adminCtx">
                <MudNavLink Href="/admin/roles" Icon="@Icons.Material.Filled.Workspaces" Match="NavLinkMatch.Prefix">
                    @L["Nav.Roles"]
                </MudNavLink>
                <MudNavLink Href="/admin/permissions" Icon="@Icons.Material.Filled.AdminPanelSettings" Match="NavLinkMatch.Prefix">
                    @L["Nav.Permissions"]
                </MudNavLink>
                <MudNavLink Href="/admin/parameters" Icon="@Icons.Material.Filled.Tune" Match="NavLinkMatch.Prefix">
                    @L["Nav.Parameters"]
                </MudNavLink>
            </AuthorizeView>
```

(This replaces the existing 3-line `AuthorizeView Roles="Admin"` block — same open/close tags, one new `MudNavLink` added inside.)

- [ ] **Step 6: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeded, 0 errors.

- [ ] **Step 7: Manual smoke test**

Run: `dotnet run --project src/MSG.BlazorApp.Web`
- Log in as `admin@msgapp.com` / `Admin@123456`.
- Navigate to Settings → Parameters (or directly to `/admin/parameters`).
- Verify the form loads with empty fields (first run), fill in From Address/Name and SMTP Host/Port, save, verify the success snackbar and that reloading the page shows the saved values (proves persistence + decrypt-on-read).
- Stop the app (`Ctrl+C`) once verified.

- [ ] **Step 8: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Admin/Parameters/ src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add /admin/parameters page for Email Settings"
```

---

### Task 10: Full solution build & test verification

**Files:** none (verification only).

- [ ] **Step 1: Full build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeded, 0 warnings related to this feature (pre-existing unrelated warnings, if any, are out of scope), 0 errors.

- [ ] **Step 2: Full test run**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests pass, including the new `ParameterServiceTests` (5), `EmailSettingsDtoValidatorTests` (5), `EmailProviderRouterTests` (3), and rewritten `SendGridEmailProviderTests` (2), plus every pre-existing test in the suite (`EmailSendJobTests`, `EmailJobServiceTests`, `FluidEmailTemplateServiceTests`, and all other services/validators) still green.

- [ ] **Step 3: Report results**

Summarize build and test output (pass/fail counts) to the user per this project's "test after every feature" rule — this is the final gate before the feature is considered done.

---

## Out of Scope (carried over from the design spec)

- Generic key-value parameter editor UI
- Multi-instance distributed `HybridCache` backing (Redis)
- Automatic migration of existing `appsettings.json` Email/Smtp/SendGrid values into the new `Parameters` row
- Per-field audit/diff history of parameter changes beyond standard `CreatedAt/UpdatedAt/UpdatedBy`
- Parameter groups other than `EmailSettings`
