# Languages Admin Feature Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a full admin CRUD feature for "Languages" (Id, Name, Code, IsEnabled — Name and Code unique), mirroring the existing Currencies feature end-to-end but using a single combined create/edit dialog instead of two separate dialogs, plus seed data for six languages.

**Architecture:** Standard Clean Architecture slice — Domain entity → EF Core config/migration → Contracts DTOs → Application interface/validators → Infrastructure service implementation → Blazor list page + combined dialog → nav entry → seed data → localization.

**Tech Stack:** .NET 10, EF Core (PostgreSQL), MudBlazor 9.x, FluentValidation + Blazored.FluentValidation, xUnit + FluentAssertions + Moq, EF Core InMemory (tests).

## Global Constraints

- No global render mode — every new page uses `@rendermode @(new InteractiveServerRenderMode())`.
- All services return `ServiceResult`/`ServiceResult<T>` — never throw to the UI.
- Server-side pagination via `MudTable.ServerData` — never client-side `Items=`.
- Forms with `MustAsync` validators MUST use `EditForm OnSubmit="Handler"` + `<FluentValidationValidator @ref="_fluentValidator" />` + `if (!await _fluentValidator.ValidateAsync()) return;` inside the handler — never `OnValidSubmit` (races the async validation task). This plan's `UpdateLanguageRequestValidator` is deliberately used for BOTH create and edit (no `Id > 0` rule) so a single dialog/model can serve both modes — this exact dual-purpose pattern already exists for `UpdateItemRequestValidator`/`ItemForm`.
- All user-facing strings go in the shared `.resx` files (`Languages.*`, `Msg.Language*`, `Validation.Language*`, `Nav.Languages`, `Permissions.Feature.Languages`) — both `SharedResource.resx` (es) and `SharedResource.en-US.resx` need matching keys.
- `IDbContextFactory<AppDbContext>` is used inside services (`await using var db = await _dbFactory.CreateDbContextAsync(ct)`) — never inject `AppDbContext` directly into a scoped service.
- Every catch block: `catch (OperationCanceledException) { throw; }` then `catch (Exception ex) { return ServiceExecution.LogAndFail(...); }`.
- Language is hard-deleted (like Currency) — no soft delete, no `HasQueryFilter`.
- Branch: all work happens on `feature/languages-admin` (already checked out). Never commit to `master`.

---

### Task 1: Domain entity, permission constant, EF Core config, and migration

**Files:**
- Create: `src/MSG.BlazorApp.Domain/Entities/Language.cs`
- Modify: `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`

**Interfaces:**
- Produces: `Language` entity (`Id`, `Name`, `Code`, `IsEnabled`, plus inherited `CreatedAt`/`CreatedBy`/`UpdatedAt`/`UpdatedBy` from `AuditableEntity`), `AppFeatures.Languages` constant, `AppDbContext.Languages` DbSet.

- [ ] **Step 1: Create the `Language` entity**

```csharp
using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class Language : AuditableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}
```

- [ ] **Step 2: Add the `Languages` permission constant**

In `src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs`, add the constant after `Currencies`:

```csharp
    public const string Currencies     = "Currencies";
    public const string Languages      = "Languages";
```

Then update the `Catalog` group to include it:

```csharp
            ["Catalog"] = [ItemCategories, Items, Currencies, Languages],
```

- [ ] **Step 3: Add the `Languages` DbSet to `AppDbContext`**

In `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`, add after the `Currencies` DbSet (currently line 28):

```csharp
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<Language> Languages => Set<Language>();
```

- [ ] **Step 4: Add the EF Core fluent configuration for `Language`**

In the same file, add right after the existing `Currency` config block (the one ending at the line with `e.HasIndex(c => c.ISO).IsUnique(); });`):

```csharp
        builder.Entity<Language>(e =>
        {
            e.ToTable("Languages");
            e.Property(l => l.Name).HasMaxLength(100).IsRequired();
            e.Property(l => l.Code).HasMaxLength(10).IsRequired();
            e.HasIndex(l => l.Name).IsUnique();
            e.HasIndex(l => l.Code).IsUnique();
        });
```

- [ ] **Step 5: Build to verify the entity and config compile**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds (0 errors).

- [ ] **Step 6: Generate the EF Core migration**

Run: `dotnet ef migrations add AddLanguages --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`
Expected: A new migration file is created under `src/MSG.BlazorApp.Infrastructure/Migrations/` (timestamp-prefixed, `_AddLanguages.cs`) containing a `CreateTable("Languages", ...)` with unique indexes on `Name` and `Code`.

- [ ] **Step 7: Apply the migration to the local database**

Run: `dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`
Expected: Command completes without error; the `Languages` table now exists in the database.

- [ ] **Step 8: Commit**

```bash
git add src/MSG.BlazorApp.Domain/Entities/Language.cs src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs src/MSG.BlazorApp.Infrastructure/Migrations/
git commit -m "feat: add Language entity, permission, and EF Core migration"
```

---

### Task 2: Contracts (DTOs) and application service interface

**Files:**
- Create: `src/MSG.BlazorApp.Contracts/Languages/LanguageDto.cs`
- Create: `src/MSG.BlazorApp.Contracts/Languages/CreateLanguageRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Languages/UpdateLanguageRequest.cs`
- Create: `src/MSG.BlazorApp.Contracts/Languages/PagedLanguageRequest.cs`
- Create: `src/MSG.BlazorApp.Application/Interfaces/ILanguageService.cs`

**Interfaces:**
- Consumes: `ServiceResult`/`ServiceResult<T>` (`src/MSG.BlazorApp.Contracts/Common/ServiceResult.cs`), `PagedResult<T>` (`src/MSG.BlazorApp.Contracts/Common/PagedResult.cs`).
- Produces: `LanguageDto { Id, Name, Code, IsEnabled, CreatedAt, CreatedBy }`, `CreateLanguageRequest { Name, Code, IsEnabled }`, `UpdateLanguageRequest { Id, Name, Code, IsEnabled }`, `PagedLanguageRequest { Page, PageSize, SortLabel, SortAscending, Search }`, and `ILanguageService` with methods `GetPagedAsync`, `GetEnabledAsync`, `GetByIdAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`, `NameExistsAsync`, `CodeExistsAsync` — used by Task 3 (validators), Task 4 (service impl), Task 6 (Blazor pages).

- [ ] **Step 1: Create `LanguageDto`**

```csharp
namespace MSG.BlazorApp.Contracts.Languages;

public class LanguageDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public bool IsEnabled { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
```

- [ ] **Step 2: Create `CreateLanguageRequest`**

```csharp
using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Languages;

public class CreateLanguageRequest
{
    [Display(Name = "Languages.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Languages.FieldCode")]
    public string Code { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;
}
```

- [ ] **Step 3: Create `UpdateLanguageRequest`**

```csharp
using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Languages;

public class UpdateLanguageRequest
{
    public int Id { get; set; }

    [Display(Name = "Languages.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Languages.FieldCode")]
    public string Code { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;
}
```

- [ ] **Step 4: Create `PagedLanguageRequest`**

```csharp
namespace MSG.BlazorApp.Contracts.Languages;

public class PagedLanguageRequest
{
    public int Page { get; set; }
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
}
```

- [ ] **Step 5: Create `ILanguageService`**

```csharp
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Languages;

namespace MSG.BlazorApp.Application.Interfaces;

public interface ILanguageService
{
    Task<ServiceResult<PagedResult<LanguageDto>>> GetPagedAsync(PagedLanguageRequest request, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<LanguageDto>>> GetEnabledAsync(CancellationToken ct = default);
    Task<ServiceResult<LanguageDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<LanguageDto>> CreateAsync(CreateLanguageRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateLanguageRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(string code, int? excludeId = null, CancellationToken ct = default);
}
```

- [ ] **Step 6: Build to verify**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds (0 errors).

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Languages/ src/MSG.BlazorApp.Application/Interfaces/ILanguageService.cs
git commit -m "feat: add Language DTOs and ILanguageService interface"
```

---

### Task 3: LanguageService implementation and DI registration (TDD)

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Services/LanguageService.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Test: `tests/MSG.BlazorApp.Tests/Services/LanguageServiceTests.cs`

**Interfaces:**
- Consumes: `ILanguageService` (Task 2), `Language` entity (Task 1), `AppDbContext.Languages` (Task 1), `AppFeatures.Languages`/`AppFeatures.Actions` (Task 1), `ServiceExecution.LogAndFail` (`src/MSG.BlazorApp.Infrastructure/Common`), `ICurrentUserService` (`src/MSG.BlazorApp.Application/Interfaces`).
- Produces: `LanguageService : ILanguageService`, registered in DI as `services.AddScoped<ILanguageService, LanguageService>();`.

- [ ] **Step 1: Write the failing test file**

Create `tests/MSG.BlazorApp.Tests/Services/LanguageServiceTests.cs`:

```csharp
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class LanguageServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly LanguageService _sut;
    private readonly Mock<ICurrentUserService> _currentUser;

    public LanguageServiceTests()
    {
        _currentUser = new Mock<ICurrentUserService>();
        _currentUser.Setup(s => s.UserId).Returns("test-user-id");
        _currentUser.Setup(s => s.IsAdmin).Returns(false);
        _currentUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, _currentUser.Object);
        _sut = new LanguageService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, NullLogger<LanguageService>.Instance);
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

    private async Task SeedAsync(params Language[] languages)
    {
        _db.Languages.AddRange(languages);
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task GetPagedAsync_ReturnsPaged()
    {
        await SeedAsync(
            new Language { Name = "English", Code = "en" },
            new Language { Name = "Español", Code = "es" },
            new Language { Name = "Italiano", Code = "it" });

        var result = await _sut.GetPagedAsync(new PagedLanguageRequest { Page = 0, PageSize = 2, SortLabel = "Name" });

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(3);
        result.Data.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetPagedAsync_SearchesByNameAndCode()
    {
        await SeedAsync(
            new Language { Name = "English", Code = "en" },
            new Language { Name = "Español", Code = "es" });

        var result = await _sut.GetPagedAsync(new PagedLanguageRequest { Page = 0, PageSize = 25, Search = "en" });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Code == "en");
    }

    [Fact]
    public async Task GetEnabledAsync_ReturnsOnlyEnabled()
    {
        await SeedAsync(
            new Language { Name = "English", Code = "en", IsEnabled = true },
            new Language { Name = "Disabled", Code = "dis", IsEnabled = false });

        var result = await _sut.GetEnabledAsync();

        result.Success.Should().BeTrue();
        result.Data!.Should().HaveCount(1);
        result.Data![0].Code.Should().Be("en");
    }

    [Fact]
    public async Task CreateAsync_LowercasesCode()
    {
        var result = await _sut.CreateAsync(new CreateLanguageRequest { Name = "Français", Code = "FR" });

        result.Success.Should().BeTrue();
        result.Data!.Code.Should().Be("fr");
        var saved = await _db.Languages.FirstOrDefaultAsync(x => x.Code == "fr");
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task DeleteAsync_Succeeds()
    {
        var language = new Language { Name = "Unused", Code = "un", IsEnabled = true };
        await SeedAsync(language);

        var result = await _sut.DeleteAsync(language.Id);

        result.Success.Should().BeTrue();
        var deleted = await _db.Languages.AsNoTracking().FirstOrDefaultAsync(x => x.Id == language.Id);
        deleted.Should().BeNull();
    }

    [Fact]
    public async Task NameExistsAsync_ReturnsTrueForDuplicate()
    {
        await SeedAsync(new Language { Name = "English", Code = "en" });

        var exists = await _sut.NameExistsAsync("english");

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task NameExistsAsync_ExcludesSelf()
    {
        var language = new Language { Name = "English", Code = "en" };
        await SeedAsync(language);

        var exists = await _sut.NameExistsAsync("English", language.Id);

        exists.Should().BeFalse();
    }

    [Fact]
    public async Task CodeExistsAsync_ReturnsTrueForDuplicate()
    {
        await SeedAsync(new Language { Name = "English", Code = "en" });

        var exists = await _sut.CodeExistsAsync("EN");

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task CodeExistsAsync_ExcludesSelf()
    {
        var language = new Language { Name = "English", Code = "en" };
        await SeedAsync(language);

        var exists = await _sut.CodeExistsAsync("en", language.Id);

        exists.Should().BeFalse();
    }
}
```

- [ ] **Step 2: Run the test to verify it fails to compile (LanguageService doesn't exist yet)**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LanguageServiceTests`
Expected: Build error — `LanguageService` (and its namespace) not found.

- [ ] **Step 3: Implement `LanguageService`**

Create `src/MSG.BlazorApp.Infrastructure/Services/LanguageService.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class LanguageService : ILanguageService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<LanguageService> _logger;

    public LanguageService(
        IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<LanguageService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<LanguageDto>>> GetPagedAsync(
        PagedLanguageRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.Languages.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search)
                    || x.Code.ToLower().Contains(search));
            }

            query = request.SortLabel switch
            {
                "Code" => request.SortAscending
                    ? query.OrderBy(x => x.Code)
                    : query.OrderByDescending(x => x.Code),
                "Name" => request.SortAscending
                    ? query.OrderBy(x => x.Name)
                    : query.OrderByDescending(x => x.Name),
                "CreatedAt" => request.SortAscending
                    ? query.OrderBy(x => x.CreatedAt)
                    : query.OrderByDescending(x => x.CreatedAt),
                _ => query.OrderBy(x => x.Name)
            };

            var totalCount = await query.CountAsync(ct);
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<PagedResult<LanguageDto>>.Ok(new PagedResult<LanguageDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<LanguageDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<IReadOnlyList<LanguageDto>>> GetEnabledAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var items = await db.Languages.AsNoTracking()
                .Where(x => x.IsEnabled)
                .OrderBy(x => x.Name)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<IReadOnlyList<LanguageDto>>.Ok(items);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<LanguageDto>>(_logger, ex, nameof(GetEnabledAsync)); }
    }

    public async Task<ServiceResult<LanguageDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var language = await db.Languages.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (language is null)
                return ServiceResult<LanguageDto>.Fail("Language not found.");

            return ServiceResult<LanguageDto>.Ok(MapToDto(language));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<LanguageDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<LanguageDto>> CreateAsync(CreateLanguageRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Languages, AppFeatures.Actions.Add)))
            return ServiceResult<LanguageDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var language = new Language
            {
                Name = request.Name.Trim(),
                Code = request.Code.Trim().ToLowerInvariant(),
                IsEnabled = request.IsEnabled
            };
            db.Languages.Add(language);
            await db.SaveChangesAsync(ct);
            return ServiceResult<LanguageDto>.Ok(MapToDto(language));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<LanguageDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateLanguageRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Languages, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var language = await db.Languages.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (language is null)
                return ServiceResult.Fail("Language not found.");

            language.Name = request.Name.Trim();
            language.Code = request.Code.Trim().ToLowerInvariant();
            language.IsEnabled = request.IsEnabled;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Languages, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var language = await db.Languages.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (language is null)
                return ServiceResult.Fail("Language not found.");

            db.Languages.Remove(language);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<bool> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var normalized = name.Trim().ToLower();
        var query = db.Languages.AsNoTracking()
            .Where(x => x.Name.ToLower() == normalized);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    public async Task<bool> CodeExistsAsync(string code, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var normalized = code.Trim().ToLower();
        var query = db.Languages.AsNoTracking()
            .Where(x => x.Code.ToLower() == normalized);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    private static LanguageDto MapToDto(Language x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        Code = x.Code,
        IsEnabled = x.IsEnabled,
        CreatedAt = x.CreatedAt,
        CreatedBy = x.CreatedBy
    };
}
```

- [ ] **Step 4: Register `LanguageService` in DI**

In `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`, add after the `ICurrencyService` registration:

```csharp
        services.AddScoped<ICurrencyService, CurrencyService>();
        services.AddScoped<ILanguageService, LanguageService>();
```

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LanguageServiceTests`
Expected: All 9 tests PASS.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/LanguageService.cs src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs tests/MSG.BlazorApp.Tests/Services/LanguageServiceTests.cs
git commit -m "feat: implement LanguageService with tests"
```

---

### Task 4: Validators (TDD)

**Files:**
- Create: `src/MSG.BlazorApp.Application/Validators/CreateLanguageRequestValidator.cs`
- Create: `src/MSG.BlazorApp.Application/Validators/UpdateLanguageRequestValidator.cs`
- Test: `tests/MSG.BlazorApp.Tests/Validators/LanguageRequestValidatorTests.cs`

**Interfaces:**
- Consumes: `ILanguageService.NameExistsAsync`/`CodeExistsAsync` (Task 2/3), `IStringLocalizer<SharedResource>` (`src/MSG.BlazorApp.Contracts/Localization`).
- Produces: `CreateLanguageRequestValidator : AbstractValidator<CreateLanguageRequest>`, `UpdateLanguageRequestValidator : AbstractValidator<UpdateLanguageRequest>`. Both auto-register via the existing `AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>()` scan — no manual DI change needed.
- **Important:** `UpdateLanguageRequestValidator` has **no** `RuleFor(x => x.Id).GreaterThan(0)` rule (unlike `UpdateCurrencyRequestValidator`) — it is deliberately reused by the single combined dialog (Task 6) for BOTH create (`Id == 0`) and edit (`Id > 0`) modes, treating `Id == 0` as "no record to exclude" in the uniqueness checks.

- [ ] **Step 1: Write the failing test file**

Create `tests/MSG.BlazorApp.Tests/Validators/LanguageRequestValidatorTests.cs`:

```csharp
using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class LanguageRequestValidatorTests
{
    private readonly Mock<ILanguageService> _languageService;
    private readonly CreateLanguageRequestValidator _create;
    private readonly UpdateLanguageRequestValidator _update;

    public LanguageRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));

        _languageService = new Mock<ILanguageService>();
        _languageService
            .Setup(s => s.NameExistsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _languageService
            .Setup(s => s.CodeExistsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _create = new CreateLanguageRequestValidator(localizer.Object, _languageService.Object);
        _update = new UpdateLanguageRequestValidator(localizer.Object, _languageService.Object);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Code = "en" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Code_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English" });
        result.ShouldHaveValidationErrorFor(x => x.Code);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Code_Exceeds10Chars()
    {
        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English", Code = "en-us-extra" });
        result.ShouldHaveValidationErrorFor(x => x.Code);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_AlreadyExists()
    {
        _languageService
            .Setup(s => s.NameExistsAsync("English", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English", Code = "en" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Code_AlreadyExists()
    {
        _languageService
            .Setup(s => s.CodeExistsAsync("en", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English", Code = "en" });
        result.ShouldHaveValidationErrorFor(x => x.Code);
    }

    [Fact]
    public async Task Create_Should_Pass_With_ValidData()
    {
        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English", Code = "en" });
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Pass_When_NameAndCodeBelongToSelf()
    {
        _languageService
            .Setup(s => s.NameExistsAsync("English", 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _languageService
            .Setup(s => s.CodeExistsAsync("en", 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _update.TestValidateAsync(new UpdateLanguageRequest { Id = 1, Name = "English", Code = "en" });
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Fail_When_Name_AlreadyExists()
    {
        _languageService
            .Setup(s => s.NameExistsAsync("English", 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _update.TestValidateAsync(new UpdateLanguageRequest { Id = 1, Name = "English", Code = "en" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Update_TreatsZeroId_AsCreateMode_ForUniquenessCheck()
    {
        var result = await _update.TestValidateAsync(new UpdateLanguageRequest { Id = 0, Name = "English", Code = "en" });
        result.ShouldNotHaveAnyValidationErrors();

        _languageService.Verify(s => s.NameExistsAsync("English", null, It.IsAny<CancellationToken>()), Times.Once);
        _languageService.Verify(s => s.CodeExistsAsync("en", null, It.IsAny<CancellationToken>()), Times.Once);
    }
}
```

- [ ] **Step 2: Run the test to verify it fails to compile**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LanguageRequestValidatorTests`
Expected: Build error — `CreateLanguageRequestValidator`/`UpdateLanguageRequestValidator` not found.

- [ ] **Step 3: Implement `CreateLanguageRequestValidator`**

```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class CreateLanguageRequestValidator : AbstractValidator<CreateLanguageRequest>
{
    public CreateLanguageRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        ILanguageService languageService)
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(10);

        RuleFor(x => x.Name)
            .MustAsync(async (name, ct) => !await languageService.NameExistsAsync(name, ct: ct))
            .WithMessage(_ => localizer["Validation.LanguageNameAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.Name));

        RuleFor(x => x.Code)
            .MustAsync(async (code, ct) => !await languageService.CodeExistsAsync(code, ct: ct))
            .WithMessage(_ => localizer["Validation.LanguageCodeAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.Code));
    }
}
```

- [ ] **Step 4: Implement `UpdateLanguageRequestValidator`**

```csharp
using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateLanguageRequestValidator : AbstractValidator<UpdateLanguageRequest>
{
    public UpdateLanguageRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        ILanguageService languageService)
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(10);

        RuleFor(x => x.Name)
            .MustAsync(async (request, name, ct) =>
                !await languageService.NameExistsAsync(name, request.Id > 0 ? request.Id : (int?)null, ct))
            .WithMessage(_ => localizer["Validation.LanguageNameAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.Name));

        RuleFor(x => x.Code)
            .MustAsync(async (request, code, ct) =>
                !await languageService.CodeExistsAsync(code, request.Id > 0 ? request.Id : (int?)null, ct))
            .WithMessage(_ => localizer["Validation.LanguageCodeAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.Code));
    }
}
```

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LanguageRequestValidatorTests`
Expected: All 9 tests PASS.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Application/Validators/CreateLanguageRequestValidator.cs src/MSG.BlazorApp.Application/Validators/UpdateLanguageRequestValidator.cs tests/MSG.BlazorApp.Tests/Validators/LanguageRequestValidatorTests.cs
git commit -m "feat: add Language request validators with tests"
```

---

### Task 5: Seed data

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs`

**Interfaces:**
- Consumes: `Language` entity (Task 1), `AppDbContext.Languages` (Task 1).
- Produces: `SeedDataService.SeedLanguagesAsync()`, called from `SeedAsync()`.

- [ ] **Step 1: Add the static seed dictionary**

In `src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs`, add after the `Currencies` dictionary (currently lines 29-33):

```csharp
    private static readonly Dictionary<string, (string isoCode, string Name)> Currencies = new() {
        ["ARS"] = ("ARS", "Peso Argentino"),
        ["USD"] = ("USD", "US Dollar"),
        ["EUR"] = ("EUR", "Euro")
    };

    private static readonly Dictionary<string, (string Name, bool IsEnabled)> Languages = new()
    {
        ["es"]    = ("Español", true),
        ["en"]    = ("English", true),
        ["pt"]    = ("Portugues", false),
        ["it"]    = ("Italiano", false),
        ["fr"]    = ("Frances", false),
        ["es-mx"] = ("Español MX", false)
    };
```

- [ ] **Step 2: Add `SeedLanguagesAsync` and call it from `SeedAsync`**

Add the call in `SeedAsync()` right after `await SeedCurrenciesAsync();`:

```csharp
            await SeedCurrenciesAsync();
            await SeedLanguagesAsync();
            await SeedCountriesAsync();
```

Add the method right after `SeedCurrenciesAsync()`:

```csharp
    private async Task SeedLanguagesAsync()
    {
        foreach (var (code, data) in Languages)
        {
            var exists = await _db.Languages.AnyAsync(l => l.Code == code);
            if (exists) continue;

            _db.Languages.Add(new Language
            {
                Code = code,
                Name = data.Name,
                IsEnabled = data.IsEnabled
            });
        }

        await _db.SaveChangesAsync();
    }
```

- [ ] **Step 3: Build to verify**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds (0 errors).

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Persistence/SeedDataService.cs
git commit -m "feat: seed default Languages data"
```

---

### Task 6: Localization keys

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

**Interfaces:**
- Produces resx keys consumed by Task 7/8: `Nav.Languages`, `Languages.Title`, `Languages.NewLanguage`, `Languages.CreateTitle`, `Languages.EditTitle`, `Languages.SearchPlaceholder`, `Languages.ColumnCode`, `Languages.ColumnName`, `Languages.ColumnEnabled`, `Languages.ColumnCreatedAt`, `Languages.ColumnActions`, `Languages.NoRecords`, `Languages.DeleteConfirmTitle`, `Languages.DeleteConfirmMessage`, `Languages.FieldName`, `Languages.FieldCode`, `Languages.FieldEnabled`, `Languages.LoadError`, `Msg.LanguageCreated`, `Msg.LanguageUpdated`, `Msg.LanguageDeleted`, `Validation.LanguageNameAlreadyExists`, `Validation.LanguageCodeAlreadyExists`, `Permissions.Feature.Languages`.

- [ ] **Step 1: Add `Nav.Languages` to `SharedResource.resx`**

Insert right after the `Nav.Currencies` entry:

```xml
  <data name="Nav.Currencies" xml:space="preserve">
    <value>Monedas</value>
  </data>
  <data name="Nav.Languages" xml:space="preserve">
    <value>Idiomas</value>
  </data>
```

- [ ] **Step 2: Add the `Languages.*` block to `SharedResource.resx`**

Insert right after the `Currencies.LoadError` entry (before `Msg.ItemCreated`):

```xml
  <data name="Currencies.LoadError" xml:space="preserve">
    <value>No se pudo cargar la moneda.</value>
  </data>
  <data name="Languages.Title" xml:space="preserve">
    <value>Idiomas</value>
  </data>
  <data name="Languages.NewLanguage" xml:space="preserve">
    <value>Nuevo Idioma</value>
  </data>
  <data name="Languages.CreateTitle" xml:space="preserve">
    <value>Nuevo Idioma</value>
  </data>
  <data name="Languages.EditTitle" xml:space="preserve">
    <value>Editar Idioma</value>
  </data>
  <data name="Languages.SearchPlaceholder" xml:space="preserve">
    <value>Buscar por código o nombre...</value>
  </data>
  <data name="Languages.ColumnCode" xml:space="preserve">
    <value>Código</value>
  </data>
  <data name="Languages.ColumnName" xml:space="preserve">
    <value>Nombre</value>
  </data>
  <data name="Languages.ColumnEnabled" xml:space="preserve">
    <value>Habilitado</value>
  </data>
  <data name="Languages.ColumnCreatedAt" xml:space="preserve">
    <value>Creado</value>
  </data>
  <data name="Languages.ColumnActions" xml:space="preserve">
    <value>Acciones</value>
  </data>
  <data name="Languages.NoRecords" xml:space="preserve">
    <value>No se encontraron idiomas.</value>
  </data>
  <data name="Languages.DeleteConfirmTitle" xml:space="preserve">
    <value>Eliminar Idioma</value>
  </data>
  <data name="Languages.DeleteConfirmMessage" xml:space="preserve">
    <value>¿Eliminar "{0}"? Esta acción no se puede deshacer.</value>
  </data>
  <data name="Languages.FieldName" xml:space="preserve">
    <value>Nombre</value>
  </data>
  <data name="Languages.FieldCode" xml:space="preserve">
    <value>Código</value>
  </data>
  <data name="Languages.FieldEnabled" xml:space="preserve">
    <value>Habilitado</value>
  </data>
  <data name="Languages.LoadError" xml:space="preserve">
    <value>No se pudo cargar el idioma.</value>
  </data>
```

- [ ] **Step 3: Add `Msg.Language*` to `SharedResource.resx`**

Insert right after `Msg.CurrencyDeleted`:

```xml
  <data name="Msg.CurrencyDeleted" xml:space="preserve">
    <value>Moneda eliminada correctamente.</value>
  </data>
  <data name="Msg.LanguageCreated" xml:space="preserve">
    <value>Idioma creado correctamente.</value>
  </data>
  <data name="Msg.LanguageUpdated" xml:space="preserve">
    <value>Idioma actualizado correctamente.</value>
  </data>
  <data name="Msg.LanguageDeleted" xml:space="preserve">
    <value>Idioma eliminado correctamente.</value>
  </data>
```

- [ ] **Step 4: Add `Validation.Language*` to `SharedResource.resx`**

Insert right after `Validation.CurrencyISOAlreadyExists`:

```xml
  <data name="Validation.CurrencyISOAlreadyExists" xml:space="preserve">
    <value>Ya existe una moneda con ese código ISO.</value>
  </data>
  <data name="Validation.LanguageNameAlreadyExists" xml:space="preserve">
    <value>Ya existe un idioma con ese nombre.</value>
  </data>
  <data name="Validation.LanguageCodeAlreadyExists" xml:space="preserve">
    <value>Ya existe un idioma con ese código.</value>
  </data>
```

- [ ] **Step 5: Add `Permissions.Feature.Languages` to `SharedResource.resx`**

Insert right after `Permissions.Feature.Currencies`:

```xml
  <data name="Permissions.Feature.Currencies" xml:space="preserve">
    <value>Monedas</value>
  </data>
  <data name="Permissions.Feature.Languages" xml:space="preserve">
    <value>Idiomas</value>
  </data>
```

- [ ] **Step 6: Repeat steps 1-5 for `SharedResource.en-US.resx` with English values**

```xml
  <data name="Nav.Currencies" xml:space="preserve">
    <value>Currencies</value>
  </data>
  <data name="Nav.Languages" xml:space="preserve">
    <value>Languages</value>
  </data>
```

```xml
  <data name="Currencies.LoadError" xml:space="preserve">
    <value>Could not load currency.</value>
  </data>
  <data name="Languages.Title" xml:space="preserve">
    <value>Languages</value>
  </data>
  <data name="Languages.NewLanguage" xml:space="preserve">
    <value>New Language</value>
  </data>
  <data name="Languages.CreateTitle" xml:space="preserve">
    <value>New Language</value>
  </data>
  <data name="Languages.EditTitle" xml:space="preserve">
    <value>Edit Language</value>
  </data>
  <data name="Languages.SearchPlaceholder" xml:space="preserve">
    <value>Search by code or name...</value>
  </data>
  <data name="Languages.ColumnCode" xml:space="preserve">
    <value>Code</value>
  </data>
  <data name="Languages.ColumnName" xml:space="preserve">
    <value>Name</value>
  </data>
  <data name="Languages.ColumnEnabled" xml:space="preserve">
    <value>Enabled</value>
  </data>
  <data name="Languages.ColumnCreatedAt" xml:space="preserve">
    <value>Created</value>
  </data>
  <data name="Languages.ColumnActions" xml:space="preserve">
    <value>Actions</value>
  </data>
  <data name="Languages.NoRecords" xml:space="preserve">
    <value>No languages found.</value>
  </data>
  <data name="Languages.DeleteConfirmTitle" xml:space="preserve">
    <value>Delete Language</value>
  </data>
  <data name="Languages.DeleteConfirmMessage" xml:space="preserve">
    <value>Delete "{0}"? This action cannot be undone.</value>
  </data>
  <data name="Languages.FieldName" xml:space="preserve">
    <value>Name</value>
  </data>
  <data name="Languages.FieldCode" xml:space="preserve">
    <value>Code</value>
  </data>
  <data name="Languages.FieldEnabled" xml:space="preserve">
    <value>Enabled</value>
  </data>
  <data name="Languages.LoadError" xml:space="preserve">
    <value>Could not load language.</value>
  </data>
```

```xml
  <data name="Msg.CurrencyDeleted" xml:space="preserve">
    <value>Currency deleted successfully.</value>
  </data>
  <data name="Msg.LanguageCreated" xml:space="preserve">
    <value>Language created successfully.</value>
  </data>
  <data name="Msg.LanguageUpdated" xml:space="preserve">
    <value>Language updated successfully.</value>
  </data>
  <data name="Msg.LanguageDeleted" xml:space="preserve">
    <value>Language deleted successfully.</value>
  </data>
```

```xml
  <data name="Validation.CurrencyISOAlreadyExists" xml:space="preserve">
    <value>A currency with that ISO code already exists.</value>
  </data>
  <data name="Validation.LanguageNameAlreadyExists" xml:space="preserve">
    <value>A language with that name already exists.</value>
  </data>
  <data name="Validation.LanguageCodeAlreadyExists" xml:space="preserve">
    <value>A language with that code already exists.</value>
  </data>
```

```xml
  <data name="Permissions.Feature.Currencies" xml:space="preserve">
    <value>Currencies</value>
  </data>
  <data name="Permissions.Feature.Languages" xml:space="preserve">
    <value>Languages</value>
  </data>
```

- [ ] **Step 7: Build to verify the resx files are well-formed**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds (0 errors, no resx XML parse errors).

- [ ] **Step 8: Commit**

```bash
git add src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add Languages localization keys (es, en-US)"
```

---

### Task 7: Language list page

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Languages/LanguageList.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Languages/LanguageList.razor.cs`

**Interfaces:**
- Consumes: `ILanguageService` (Task 3), `LanguageDto`/`PagedLanguageRequest`/`UpdateLanguageRequest` (Task 2), `INotificationService` (`src/MSG.BlazorApp.Web/Services`), resx keys from Task 6.
- Produces: page at route `/catalog/languages`; opens `LanguageFormDialog` (Task 8) via `OpenFormDialog(int? languageId)` — `null` for create, an id for edit.

- [ ] **Step 1: Create `LanguageList.razor`**

```razor
@page "/catalog/languages"
@rendermode @(new InteractiveServerRenderMode())
@attribute [Authorize(Policy = "Permission:Languages.View")]
@using MSG.BlazorApp.Contracts.Languages

<AppPageTitle Title="@L["Languages.Title"]" />

<div class="d-flex flex-column" style="height: calc(100dvh - 96px);">
    <MudText Typo="Typo.h4" Class="mb-4">@L["Languages.Title"]</MudText>

    <MudPaper Elevation="2" Class="pa-4 d-flex flex-column" Style="flex: 1; min-height: 0; overflow: hidden;">
        <MudGrid Class="mb-3" Spacing="2">
            <MudItem xs="12" sm="6" md="4">
                <MudTextField T="string"
                              @bind-Value="_searchString"
                              Immediate="true"
                              DebounceInterval="400"
                              OnDebounceIntervalElapsed="@(() => _table.ReloadServerData())"
                              Placeholder="@L["Languages.SearchPlaceholder"]"
                              Adornment="Adornment.Start"
                              AdornmentIcon="@Icons.Material.Filled.Search"
                              Variant="Variant.Outlined"
                              Margin="Margin.Dense"
                              FullWidth="true" />
            </MudItem>
            <MudItem xs="12" sm="6" md="8" Class="d-flex justify-end align-center">
                <AuthorizeView Policy="Permission:Languages.Add">
                    <MudButton Variant="Variant.Filled"
                               Color="Color.Primary"
                               StartIcon="@Icons.Material.Filled.Add"
                               OnClick="@(() => OpenFormDialog(null))">
                        @L["Languages.NewLanguage"]
                    </MudButton>
                </AuthorizeView>
            </MudItem>
        </MudGrid>

        <div style="flex: 1; min-height: 0;">
            <MudTable @ref="_table"
                      T="LanguageDto"
                      ServerData="ServerReload"
                      Dense="true"
                      Hover="true"
                      FixedHeader="true"
                      FixedFooter="true"
                      Style="height: 100%;"
                      Height="calc(100% - 52px)">
                <HeaderContent>
                    <MudTh><MudTableSortLabel T="LanguageDto" SortLabel="Name" InitialDirection="SortDirection.Ascending">@L["Languages.ColumnName"]</MudTableSortLabel></MudTh>
                    <MudTh><MudTableSortLabel T="LanguageDto" SortLabel="Code">@L["Languages.ColumnCode"]</MudTableSortLabel></MudTh>
                    <MudTh>@L["Languages.ColumnEnabled"]</MudTh>
                    <MudTh><MudTableSortLabel T="LanguageDto" SortLabel="CreatedAt">@L["Languages.ColumnCreatedAt"]</MudTableSortLabel></MudTh>
                    <MudTh>@L["Languages.ColumnActions"]</MudTh>
                </HeaderContent>
                <RowTemplate>
                    <MudTd>@context.Name</MudTd>
                    <MudTd><strong>@context.Code</strong></MudTd>
                    <MudTd>
                        <AuthorizeView Policy="Permission:Languages.Edit" Context="toggleCtx">
                            <Authorized>
                                <MudSwitch T="bool" Value="context.IsEnabled"
                                           ValueChanged="@(v => ToggleEnabled(context, v))"
                                           Color="Color.Success" />
                            </Authorized>
                            <NotAuthorized>
                                <MudIcon Icon="@(context.IsEnabled ? Icons.Material.Filled.CheckCircle : Icons.Material.Filled.Cancel)"
                                         Color="@(context.IsEnabled ? Color.Success : Color.Default)" />
                            </NotAuthorized>
                        </AuthorizeView>
                    </MudTd>
                    <MudTd>@context.CreatedAt.ToString("yyyy-MM-dd HH:mm")</MudTd>
                    <MudTd>
                        <AuthorizeView Policy="Permission:Languages.Edit" Context="editCtx">
                            <MudIconButton Icon="@Icons.Material.Filled.Edit"
                                           Size="Size.Small"
                                           OnClick="@(() => OpenFormDialog(context.Id))" />
                        </AuthorizeView>
                        <AuthorizeView Policy="Permission:Languages.Delete" Context="delCtx">
                            <MudIconButton Icon="@Icons.Material.Filled.Delete"
                                           Size="Size.Small"
                                           Color="Color.Error"
                                           OnClick="@(() => DeleteLanguage(context))" />
                        </AuthorizeView>
                    </MudTd>
                </RowTemplate>
                <NoRecordsContent>
                    <MudText Class="pa-4">@L["Languages.NoRecords"]</MudText>
                </NoRecordsContent>
                <PagerContent>
                    <MudTablePager PageSizeOptions="new int[] { 25, 50, 100 }" />
                </PagerContent>
            </MudTable>
        </div>
    </MudPaper>
</div>
```

- [ ] **Step 2: Create `LanguageList.razor.cs`**

```csharp
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Languages;

public partial class LanguageList
{
    [Inject] private ILanguageService LanguageService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private MudTable<LanguageDto> _table = default!;
    private string _searchString = string.Empty;

    private async Task<TableData<LanguageDto>> ServerReload(TableState state, CancellationToken ct)
    {
        try
        {
            var request = new PagedLanguageRequest
            {
                Page = state.Page,
                PageSize = state.PageSize,
                SortLabel = state.SortLabel ?? "Name",
                SortAscending = state.SortDirection != SortDirection.Descending,
                Search = _searchString
            };

            var result = await LanguageService.GetPagedAsync(request, ct);
            if (!result.Success)
                return new TableData<LanguageDto> { Items = [], TotalItems = 0 };

            return new TableData<LanguageDto>
            {
                Items = result.Data?.Items ?? [],
                TotalItems = result.Data?.TotalCount ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<LanguageDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task OpenFormDialog(int? languageId)
    {
        var title = languageId is null ? L["Languages.CreateTitle"] : L["Languages.EditTitle"];
        var parameters = new DialogParameters<LanguageFormDialog>
        {
            { x => x.LanguageId, languageId }
        };
        var dialog = await DialogService.ShowAsync<LanguageFormDialog>(title, parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false })
            await _table.ReloadServerData();
    }

    private async Task ToggleEnabled(LanguageDto language, bool newValue)
    {
        var request = new UpdateLanguageRequest
        {
            Id = language.Id,
            Name = language.Name,
            Code = language.Code,
            IsEnabled = newValue
        };
        var result = await LanguageService.UpdateAsync(request);
        if (result.Success)
            await _table.ReloadServerData();
        else
            Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
    }

    private async Task DeleteLanguage(LanguageDto language)
    {
        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Languages.DeleteConfirmTitle"],
            string.Format(L["Languages.DeleteConfirmMessage"], language.Name),
            yesText: L["Common.Delete"],
            cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await LanguageService.DeleteAsync(language.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.LanguageDeleted"]);
                await _table.ReloadServerData();
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
            }
        }
    }
}
```

- [ ] **Step 3: Build to verify**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds — note it will fail until Task 8 creates `LanguageFormDialog`. If Task 8 has not been done yet, expect a compile error referencing `LanguageFormDialog`; if you're doing tasks in order, do this build check only after Task 8's Step 1.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Admin/Languages/LanguageList.razor src/MSG.BlazorApp.Web/Components/Pages/Admin/Languages/LanguageList.razor.cs
git commit -m "feat: add Languages list page"
```

---

### Task 8: Combined create/edit dialog

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Languages/LanguageFormDialog.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Admin/Languages/LanguageFormDialog.razor.cs`

**Interfaces:**
- Consumes: `ILanguageService` (Task 3), `CreateLanguageRequest`/`UpdateLanguageRequest`/`LanguageDto` (Task 2), `UpdateLanguageRequestValidator` (Task 4, resolved automatically by `FluentValidationValidator`), `IMudDialogInstance`, `INotificationService`.
- Produces: `LanguageFormDialog` component with `[Parameter] public int? LanguageId { get; set; }` — consumed by `LanguageList.OpenFormDialog` (Task 7).

- [ ] **Step 1: Create `LanguageFormDialog.razor`**

```razor
@using Blazored.FluentValidation
@using MSG.BlazorApp.Contracts.Languages

<MudDialog>
    <TitleContent>@(LanguageId is null ? L["Languages.CreateTitle"] : L["Languages.EditTitle"])</TitleContent>
    <DialogContent>
        @if (_loading)
        {
            <MudProgressCircular Indeterminate="true" />
        }
        else
        {
            <EditForm Model="_model" OnSubmit="HandleSubmit">
                <FluentValidationValidator @ref="_fluentValidator" />
                <MudGrid>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_model.Name"
                                      Label="@L["Languages.FieldName"]"
                                      Variant="Variant.Outlined"
                                      For="@(() => _model.Name)" />
                    </MudItem>
                    <MudItem xs="12" sm="6">
                        <MudTextField @bind-Value="_model.Code"
                                      Label="@L["Languages.FieldCode"]"
                                      Variant="Variant.Outlined"
                                      For="@(() => _model.Code)" />
                    </MudItem>
                    <MudItem xs="12">
                        <MudSwitch @bind-Value="_model.IsEnabled"
                                   Label="@L["Languages.FieldEnabled"]"
                                   Color="Color.Success" />
                    </MudItem>
                </MudGrid>
                <MudButton ButtonType="ButtonType.Submit"
                           Variant="Variant.Filled"
                           Color="Color.Primary"
                           Class="mt-3"
                           Disabled="_saving">
                    @(_saving ? L["Common.Saving"] : L["Common.Save"])
                </MudButton>
            </EditForm>
        }
    </DialogContent>
    <DialogActions>
        <MudButton OnClick="Cancel">@L["Common.Cancel"]</MudButton>
    </DialogActions>
</MudDialog>
```

- [ ] **Step 2: Create `LanguageFormDialog.razor.cs`**

```csharp
using Blazored.FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Languages;

public partial class LanguageFormDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Parameter] public int? LanguageId { get; set; }

    [Inject] private ILanguageService LanguageService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private FluentValidationValidator _fluentValidator = default!;
    private readonly UpdateLanguageRequest _model = new();
    private bool _loading;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        if (LanguageId is null)
        {
            _model.IsEnabled = true;
            return;
        }

        _loading = true;
        var result = await LanguageService.GetByIdAsync(LanguageId.Value);
        if (!result.Success || result.Data is null)
        {
            Notification.ShowError(L["Languages.LoadError"]);
            MudDialog.Cancel();
            return;
        }

        _model.Id = result.Data.Id;
        _model.Name = result.Data.Name;
        _model.Code = result.Data.Code;
        _model.IsEnabled = result.Data.IsEnabled;
        _loading = false;
    }

    private async Task HandleSubmit()
    {
        if (!await _fluentValidator.ValidateAsync())
            return;

        _saving = true;
        try
        {
            if (LanguageId is null)
                await HandleCreate();
            else
                await HandleUpdate();
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task HandleCreate()
    {
        var request = new CreateLanguageRequest
        {
            Name = _model.Name,
            Code = _model.Code,
            IsEnabled = _model.IsEnabled
        };

        var result = await LanguageService.CreateAsync(request);
        if (result.Success)
        {
            Notification.ShowSuccess(L["Msg.LanguageCreated"]);
            MudDialog.Close(DialogResult.Ok(true));
        }
        else
        {
            Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
        }
    }

    private async Task HandleUpdate()
    {
        var result = await LanguageService.UpdateAsync(_model);
        if (result.Success)
        {
            Notification.ShowSuccess(L["Msg.LanguageUpdated"]);
            MudDialog.Close(DialogResult.Ok(true));
        }
        else
        {
            Notification.ShowError(result.Message ?? L["Errors.GenericError"]);
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
```

- [ ] **Step 3: Build to verify (both list page and dialog now compile together)**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds (0 errors).

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Admin/Languages/LanguageFormDialog.razor src/MSG.BlazorApp.Web/Components/Pages/Admin/Languages/LanguageFormDialog.razor.cs
git commit -m "feat: add combined Language create/edit dialog"
```

---

### Task 9: Navigation menu entry

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`

**Interfaces:**
- Consumes: `Nav.Languages` resx key (Task 6), route `/catalog/languages` (Task 7), permission `Languages.View` (Task 1).

- [ ] **Step 1: Add the nav entry**

In `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`, insert right after the Currencies `AuthorizeView` block (currently lines 35-39):

```razor
            <AuthorizeView Policy="Permission:Currencies.View" Context="currenciesCtx">
                <MudNavLink Href="/catalog/currencies" Icon="@Icons.Material.Filled.AttachMoney" Match="NavLinkMatch.Prefix">
                    @L["Nav.Currencies"]
                </MudNavLink>
            </AuthorizeView>
            <AuthorizeView Policy="Permission:Languages.View" Context="languagesCtx">
                <MudNavLink Href="/catalog/languages" Icon="@Icons.Material.Filled.Language" Match="NavLinkMatch.Prefix">
                    @L["Nav.Languages"]
                </MudNavLink>
            </AuthorizeView>
```

- [ ] **Step 2: Build to verify**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds (0 errors).

- [ ] **Step 3: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor
git commit -m "feat: add Languages nav menu entry"
```

---

### Task 10: Full verification

**Files:** None (verification only).

- [ ] **Step 1: Full solution build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds (0 errors, 0 new warnings beyond pre-existing baseline).

- [ ] **Step 2: Full test run**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: All tests PASS, including the 9 `LanguageServiceTests` and 9 `LanguageRequestValidatorTests` added in Tasks 3-4.

- [ ] **Step 3: Apply the migration (if not already applied) and run the app**

Run: `dotnet ef database update --project src/MSG.BlazorApp.Infrastructure --startup-project src/MSG.BlazorApp.Web`
Run: `dotnet run --project src/MSG.BlazorApp.Web`
Expected: App starts; on first run against a fresh database, `SeedLanguagesAsync` inserts the 6 seed languages.

- [ ] **Step 4: Manual smoke test in the browser**

- Log in as `admin@msgapp.com` / `Admin@123456`.
- Navigate to `/catalog/languages` (or click "Idiomas"/"Languages" in the nav menu).
- Verify the table shows 6 rows: Español(es, enabled), English(en, enabled), Portugues(pt, disabled), Italiano(it, disabled), Frances(fr, disabled), Español MX(es-mx, disabled).
- Click "Nuevo Idioma"/"New Language", create one with a unique Name/Code — verify it appears in the table and a success toast shows.
- Try creating a duplicate Name or Code — verify the inline validation error shows and the dialog does not submit.
- Click the edit icon on a row — verify the same dialog opens pre-filled, edit the Name, save — verify the table updates and a success toast shows.
- Toggle the Enabled switch on a row directly from the table — verify it persists after a page refresh.
- Delete a language you just created — verify the confirmation dialog appears and the row disappears after confirming.

- [ ] **Step 5: Report results**

Report the build output, test output (pass/fail counts), and manual smoke test results back to the user before considering the feature done.

---

## Execution Notes

- All tasks are ordered by dependency: Domain → Contracts → Service (with tests) → Validators (with tests) → Seed data → Localization → Web pages → Nav → Verification.
- Task 7 (list page) references `LanguageFormDialog` (Task 8) — if executing strictly task-by-task, expect Task 7's build-check step to fail until Task 8's Step 1 is also done; do Tasks 7 and 8 back-to-back if that matters to your workflow, or simply treat the build check in Task 7 Step 3 as informational until Task 8 completes.
- Every task's final step is a commit on `feature/languages-admin`. Do not merge to `master` as part of this plan — that is a separate, explicit step the user must request.
