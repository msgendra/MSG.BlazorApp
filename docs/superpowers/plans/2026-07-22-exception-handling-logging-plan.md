# Exception Handling & Logging Safety Net Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Guarantee every exception in the solution is logged with full context (not just a message string) and that no unhandled exception crashes silently — covering the service layer, Blazor UI, Hangfire jobs, and the API project.

**Architecture:** A shared `ServiceExecution.LogAndFail(...)` helper replaces every catch-and-swallow site across ~14 Infrastructure services (one-line change per site); four Identity-based services that currently have no try/catch at all get one added. A global Blazor `<ErrorBoundary>` + `blazor-error-ui` banner catch anything that still escapes into the UI. A Hangfire `IElectStateFilter` logs every job failure. Serilog config gets two small fixes (a missing package, a log-level floor). The API project gets a `IExceptionHandler` + `ProblemDetails`.

**Tech Stack:** .NET 10, Serilog, Hangfire, Blazor Server, xUnit + Moq + FluentAssertions, EF Core InMemory provider for service tests.

## Global Constraints

- Deviation from the design doc's illustrative pseudocode: the design sketched an `ExecuteAsync(action)` wrapper. This plan instead uses a smaller `ServiceExecution.LogAndFail(logger, ex, operationName)` helper that only replaces the `catch (Exception ex)` line itself, not the whole method body. Same behavior (log full exception, return a safe generic message), far smaller diff per call site (no need to re-indent every method body across 14 files). Flagged here for visibility since it changes the design doc's sketch, not its contract.
- User-facing failure message for any caught generic exception is exactly: `"An unexpected error occurred. Please try again."` — do not vary this text per service.
- `catch (OperationCanceledException) { throw; }` blocks are untouched everywhere they already exist — only the `catch (Exception ex)` line changes.
- `CountryService`, `ProvinceService`, `CityService`, and `RoleService` currently have **no unit test file** in `tests/MSG.BlazorApp.Tests/Services/`. This plan does not backfill full test suites for them — that's pre-existing coverage debt unrelated to this feature. Their tasks below only add the logger dependency and confirm the solution still builds.
- Every task that touches a service with an existing test file must update that test's constructor call to pass a logger (`NullLogger<T>.Instance` from `Microsoft.Extensions.Logging.Abstractions`) and confirm all existing tests in that file still pass unmodified otherwise (the business-logic failure messages asserted in those tests come from explicit `ServiceResult.Fail(...)` calls outside the `catch` blocks, so they are not affected by this change).
- Run `dotnet build MSG.BlazorApp.slnx` and `dotnet test MSG.BlazorApp.slnx` at the end of every task; only commit on green.

---

### Task 1: `ServiceExecution` helper + unit tests

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Common/ServiceExecution.cs`
- Create: `tests/MSG.BlazorApp.Tests/Common/ServiceExecutionTests.cs`

**Interfaces:**
- Produces: `ServiceExecution.LogAndFail<T>(ILogger logger, Exception ex, string operationName) : ServiceResult<T>` and `ServiceExecution.LogAndFail(ILogger logger, Exception ex, string operationName) : ServiceResult` — every later task in this plan calls one of these two overloads.

- [ ] **Step 1: Write the failing tests**

```csharp
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using MSG.BlazorApp.Infrastructure.Common;

namespace MSG.BlazorApp.Tests.Common;

public class ServiceExecutionTests
{
    [Fact]
    public void LogAndFail_Generic_LogsExceptionAndReturnsGenericMessage()
    {
        var logger = new Mock<ILogger<ServiceExecutionTests>>();
        var ex = new InvalidOperationException("raw db message");

        var result = ServiceExecution.LogAndFail<string>(logger.Object, ex, "TestOperation");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("An unexpected error occurred. Please try again.");
        result.Message.Should().NotContain("raw db message");
        logger.Verify(l => l.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            ex,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public void LogAndFail_NonGeneric_LogsExceptionAndReturnsGenericMessage()
    {
        var logger = new Mock<ILogger<ServiceExecutionTests>>();
        var ex = new InvalidOperationException("raw db message");

        var result = ServiceExecution.LogAndFail(logger.Object, ex, "TestOperation");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("An unexpected error occurred. Please try again.");
        logger.Verify(l => l.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            ex,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~ServiceExecutionTests`
Expected: FAIL (compile error — `ServiceExecution` doesn't exist yet)

- [ ] **Step 3: Implement `ServiceExecution`**

```csharp
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Infrastructure.Common;

public static class ServiceExecution
{
    private const string GenericFailureMessage = "An unexpected error occurred. Please try again.";

    public static ServiceResult<T> LogAndFail<T>(ILogger logger, Exception ex, string operationName)
    {
        logger.LogError(ex, "Unhandled exception in {Operation}", operationName);
        return ServiceResult<T>.Fail(GenericFailureMessage);
    }

    public static ServiceResult LogAndFail(ILogger logger, Exception ex, string operationName)
    {
        logger.LogError(ex, "Unhandled exception in {Operation}", operationName);
        return ServiceResult.Fail(GenericFailureMessage);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~ServiceExecutionTests`
Expected: PASS (2 tests)

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Common/ServiceExecution.cs tests/MSG.BlazorApp.Tests/Common/ServiceExecutionTests.cs
git commit -m "feat: add ServiceExecution.LogAndFail helper for consistent exception logging"
```

---

### Task 2: Migrate `CurrencyService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/CurrencyService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/CurrencyServiceTests.cs`

**Interfaces:**
- Consumes: `ServiceExecution.LogAndFail<T>`/`LogAndFail` from Task 1.

- [ ] **Step 1: Add `using` statements and `ILogger` field**

In `CurrencyService.cs`, change:
```csharp
using Microsoft.EntityFrameworkCore;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class CurrencyService : ICurrencyService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;

    public CurrencyService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
    }
```
to:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class CurrencyService : ICurrencyService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<CurrencyService> _logger;

    public CurrencyService(
        IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<CurrencyService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _logger = logger;
    }
```

- [ ] **Step 2: Replace the 6 catch sites**

Each of these exact lines in `CurrencyService.cs`:

| Line | Before | After |
|---|---|---|
| 67 | `catch (Exception ex) { return ServiceResult<PagedResult<CurrencyDto>>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<CurrencyDto>>(_logger, ex, nameof(GetPagedAsync)); }` |
| 84 | `catch (Exception ex) { return ServiceResult<IReadOnlyList<CurrencyDto>>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<CurrencyDto>>(_logger, ex, nameof(GetEnabledAsync)); }` |
| 100 | `catch (Exception ex) { return ServiceResult<CurrencyDto>.Fail(ex.Message); }` (in `GetByIdAsync`) | `catch (Exception ex) { return ServiceExecution.LogAndFail<CurrencyDto>(_logger, ex, nameof(GetByIdAsync)); }` |
| 122 | `catch (Exception ex) { return ServiceResult<CurrencyDto>.Fail(ex.Message); }` (in `CreateAsync`) | `catch (Exception ex) { return ServiceExecution.LogAndFail<CurrencyDto>(_logger, ex, nameof(CreateAsync)); }` |
| 144 | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` (in `UpdateAsync`) | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }` |
| 168 | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` (in `DeleteAsync`) | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }` |

(Lines 100 and 122 have identical current text — use the surrounding method name from the table to disambiguate which occurrence to change; likewise for 144/168.)

- [ ] **Step 3: Update the test's constructor call**

In `CurrencyServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` to the usings block, then change:
```csharp
_sut = new CurrencyService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object);
```
to:
```csharp
_sut = new CurrencyService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, NullLogger<CurrencyService>.Instance);
```

- [ ] **Step 4: Run tests**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~CurrencyServiceTests`
Expected: PASS (all existing tests, unchanged assertions)

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/CurrencyService.cs tests/MSG.BlazorApp.Tests/Services/CurrencyServiceTests.cs
git commit -m "fix: log exceptions in CurrencyService instead of swallowing them"
```

---

### Task 3: Migrate `CountryService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/CountryService.cs`

**Interfaces:**
- Consumes: `ServiceExecution.LogAndFail<T>`/`LogAndFail` from Task 1.

- [ ] **Step 1: Add `using` statements, `ILogger` field, and constructor parameter**

Add `using Microsoft.Extensions.Logging;` and `using MSG.BlazorApp.Infrastructure.Common;` to the usings block. Change:
```csharp
public class CountryService : ICountryService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;

    public CountryService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser)
    {
```
to:
```csharp
public class CountryService : ICountryService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<CountryService> _logger;

    public CountryService(
        IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<CountryService> logger)
    {
        _logger = logger;
```
(keep the existing two body assignment lines, just add the `_logger = logger;` line alongside them)

- [ ] **Step 2: Replace the 6 catch sites**

| Line | Before | After (method) |
|---|---|---|
| 68 | `catch (Exception ex) { return ServiceResult<PagedResult<CountryDto>>.Fail(ex.Message); }` | `ServiceExecution.LogAndFail<PagedResult<CountryDto>>(_logger, ex, nameof(GetPagedAsync))` |
| 85 | `catch (Exception ex) { return ServiceResult<IReadOnlyList<CountryDto>>.Fail(ex.Message); }` | `ServiceExecution.LogAndFail<IReadOnlyList<CountryDto>>(_logger, ex, nameof(GetEnabledAsync))` |
| 101 | `catch (Exception ex) { return ServiceResult<CountryDto>.Fail(ex.Message); }` (`GetByIdAsync`) | `ServiceExecution.LogAndFail<CountryDto>(_logger, ex, nameof(GetByIdAsync))` |
| 126 | `catch (Exception ex) { return ServiceResult<CountryDto>.Fail(ex.Message); }` (`CreateAsync`) | `ServiceExecution.LogAndFail<CountryDto>(_logger, ex, nameof(CreateAsync))` |
| 151 | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` (`UpdateAsync`) | `ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync))` |
| 175 | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` (`DeleteAsync`) | `ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync))` |

Replace each `catch (Exception ex) { return ... }` body with `catch (Exception ex) { return <After expression>; }`.

- [ ] **Step 3: Build (no test file exists for this service today — see Global Constraints)**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: Build succeeds (0 errors)

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/CountryService.cs
git commit -m "fix: log exceptions in CountryService instead of swallowing them"
```

---

### Task 4: Migrate `ProvinceService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ProvinceService.cs`

Same shape as Task 3. Constructor becomes `ProvinceService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<ProvinceService> logger)` with `_logger` field/assignment added.

Catch site replacements (exact current line → new catch body):

| Line | Method | Before | After |
|---|---|---|---|
| 70 | `GetPagedAsync` | `catch (Exception ex) { return ServiceResult<PagedResult<ProvinceDto>>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<ProvinceDto>>(_logger, ex, nameof(GetPagedAsync)); }` |
| 91 | `GetAllAsync` | `catch (Exception ex) { return ServiceResult<IReadOnlyList<ProvinceDto>>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<ProvinceDto>>(_logger, ex, nameof(GetAllAsync)); }` |
| 108 | `GetByIdAsync` | `catch (Exception ex) { return ServiceResult<ProvinceDto>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<ProvinceDto>(_logger, ex, nameof(GetByIdAsync)); }` |
| 135 | `CreateAsync` | `catch (Exception ex) { return ServiceResult<ProvinceDto>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<ProvinceDto>(_logger, ex, nameof(CreateAsync)); }` |
| 160 | `UpdateAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }` |
| 184 | `DeleteAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }` |

(Lines 160/184 share identical current text — use the line number and enclosing method from this table to pick the right occurrence.)

- [ ] **Step 1: Add usings, field, constructor** (same pattern as Task 3 Step 1)
- [ ] **Step 2: Replace all 6 catch lines** exactly as shown in the table above
- [ ] **Step 3: Run `dotnet build MSG.BlazorApp.slnx`** — expect 0 errors
- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/ProvinceService.cs
git commit -m "fix: log exceptions in ProvinceService instead of swallowing them"
```

---

### Task 5: Migrate `CityService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/CityService.cs`

Same shape as Task 3. Constructor becomes `CityService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<CityService> logger)`.

Catch sites (5 total — confirmed method names):

| Line | Method | Before | After |
|---|---|---|---|
| 79 | `GetPagedAsync` | `catch (Exception ex) { return ServiceResult<PagedResult<CityDto>>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<CityDto>>(_logger, ex, nameof(GetPagedAsync)); }` |
| 97 | `GetByIdAsync` | `catch (Exception ex) { return ServiceResult<CityDto>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<CityDto>(_logger, ex, nameof(GetByIdAsync)); }` |
| 127 | `CreateAsync` | `catch (Exception ex) { return ServiceResult<CityDto>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<CityDto>(_logger, ex, nameof(CreateAsync)); }` |
| 155 | `UpdateAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }` |
| 175 | `DeleteAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }` |

(Lines 97/127 share identical current text, as do 155/175 — use the line number and method from this table to pick the right occurrence.)

- [ ] **Step 1: Add usings, field, constructor**
- [ ] **Step 2: Replace all 5 catch lines** exactly as shown in the table above
- [ ] **Step 3: Run `dotnet build MSG.BlazorApp.slnx`** — expect 0 errors
- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/CityService.cs
git commit -m "fix: log exceptions in CityService instead of swallowing them"
```

---

### Task 6: Migrate `ItemService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs`

Constructor: `ItemService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<ItemService> logger)`.

Catch sites (5 total — confirmed method names):

| Line | Method | Before | After |
|---|---|---|---|
| 97 | `GetPagedAsync` | `catch (Exception ex) { return ServiceResult<PagedResult<ItemDto>>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<ItemDto>>(_logger, ex, nameof(GetPagedAsync)); }` |
| 117 | `GetByIdAsync` | `catch (Exception ex) { return ServiceResult<ItemDto>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<ItemDto>(_logger, ex, nameof(GetByIdAsync)); }` |
| 148 | `CreateAsync` | `catch (Exception ex) { return ServiceResult<ItemDto>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<ItemDto>(_logger, ex, nameof(CreateAsync)); }` |
| 172 | `UpdateAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }` |
| 192 | `DeleteAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }` |

(Lines 117/148 share identical current text — use the line number and method from this table to pick the right occurrence.)

- [ ] **Step 1: Add usings, field, constructor**
- [ ] **Step 2: Replace all 5 catch lines** exactly as shown in the table above
- [ ] **Step 3: Update test constructor call** — in `ItemServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` if absent, then change:
```csharp
_sut = new ItemService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object);
```
to:
```csharp
_sut = new ItemService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, NullLogger<ItemService>.Instance);
```
- [ ] **Step 4: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~ItemServiceTests`** — expect PASS
- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/ItemService.cs tests/MSG.BlazorApp.Tests/Services/ItemServiceTests.cs
git commit -m "fix: log exceptions in ItemService instead of swallowing them"
```

---

### Task 7: Migrate `ItemCategoryService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs`

This service's constructor already has 3 parameters (`dbFactory, env, currentUser`) — add `ILogger<ItemCategoryService> logger` as a 4th.

Catch sites (7 total — confirmed method names):

| Line | Method | Before | After |
|---|---|---|---|
| 71 | `GetPagedAsync` | `catch (Exception ex) { return ServiceResult<PagedResult<ItemCategoryDto>>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<ItemCategoryDto>>(_logger, ex, nameof(GetPagedAsync)); }` |
| 87 | `GetByIdAsync` | `catch (Exception ex) { return ServiceResult<ItemCategoryDto>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<ItemCategoryDto>(_logger, ex, nameof(GetByIdAsync)); }` |
| 109 | `CreateAsync` | `catch (Exception ex) { return ServiceResult<ItemCategoryDto>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<ItemCategoryDto>(_logger, ex, nameof(CreateAsync)); }` |
| 131 | `UpdateAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }` |
| 160 | `DeleteAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }` |
| 176 | `GetAllAsync` | `catch (Exception ex) { return ServiceResult<IReadOnlyList<ItemCategoryDto>>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<ItemCategoryDto>>(_logger, ex, nameof(GetAllAsync)); }` |
| 209 | `SaveImageAsync` | `catch (Exception ex) { return ServiceResult<string>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<string>(_logger, ex, nameof(SaveImageAsync)); }` |

(Lines 87/109 share identical current text, as do 131/160 — use the line number and method from this table to pick the right occurrence.)

- [ ] **Step 1: Add usings, field, constructor 4th parameter**
- [ ] **Step 2: Replace all 7 catch lines** exactly as shown in the table above
- [ ] **Step 3: Update test constructor call** — in `ItemCategoryServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` if absent, then change:
```csharp
_sut = new ItemCategoryService(new TestDbContextFactory(options, currentUser.Object), env.Object, currentUser.Object);
```
to:
```csharp
_sut = new ItemCategoryService(new TestDbContextFactory(options, currentUser.Object), env.Object, currentUser.Object, NullLogger<ItemCategoryService>.Instance);
```
- [ ] **Step 4: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~ItemCategoryServiceTests`** — expect PASS
- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/ItemCategoryService.cs tests/MSG.BlazorApp.Tests/Services/ItemCategoryServiceTests.cs
git commit -m "fix: log exceptions in ItemCategoryService instead of swallowing them"
```

---

### Task 8: Migrate `ItemMultimediaService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ItemMultimediaService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/ItemMultimediaServiceTests.cs`

Constructor currently `ItemMultimediaService(IDbContextFactory<AppDbContext> dbFactory, IWebHostEnvironment env)` — add `ILogger<ItemMultimediaService> logger` as a 3rd parameter.

Catch sites (6 total — confirmed method names):

| Line | Method | Before | After |
|---|---|---|---|
| 43 | `SaveFileAsync` | `catch (Exception ex) { return ServiceResult<string>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<string>(_logger, ex, nameof(SaveFileAsync)); }` |
| 66 | `AddAsync` | `catch (Exception ex) { return ServiceResult<ItemMultimediaDto>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<ItemMultimediaDto>(_logger, ex, nameof(AddAsync)); }` |
| 87 | `UpdateAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }` |
| 105 | `DeleteAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }` |
| 128 | `ReorderAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(ReorderAsync)); }` |
| 147 | `SetPrimaryAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(SetPrimaryAsync)); }` |

(Lines 87/105/128/147 share identical current text — use the line number and method from this table to pick the right occurrence.)

- [ ] **Step 1: Add usings, field, constructor 3rd parameter**
- [ ] **Step 2: Replace all 6 catch lines** exactly as shown in the table above
- [ ] **Step 3: Update test constructor call** — in `ItemMultimediaServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` if absent, then change:
```csharp
_sut = new ItemMultimediaService(new TestDbContextFactory(options, currentUser.Object), env.Object);
```
to:
```csharp
_sut = new ItemMultimediaService(new TestDbContextFactory(options, currentUser.Object), env.Object, NullLogger<ItemMultimediaService>.Instance);
```
- [ ] **Step 4: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~ItemMultimediaServiceTests`** — expect PASS
- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/ItemMultimediaService.cs tests/MSG.BlazorApp.Tests/Services/ItemMultimediaServiceTests.cs
git commit -m "fix: log exceptions in ItemMultimediaService instead of swallowing them"
```

---

### Task 9: Migrate `ParameterService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ParameterService.cs`

This service already has `ILogger<ParameterService> _logger` injected (used today only for the narrow `Unprotect` `CryptographicException` catch at line 129-133 — leave that one exactly as-is, it's a deliberate, more specific handler). Only the two generic catches need to change:

| Line | Before | After |
|---|---|---|
| 49 | `catch (Exception ex) { return ServiceResult<EmailSettingsDto>.Fail(ex.Message); }` (in `GetEmailSettingsAsync`) | `catch (Exception ex) { return ServiceExecution.LogAndFail<EmailSettingsDto>(_logger, ex, nameof(GetEmailSettingsAsync)); }` |
| 91 | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` (in `UpdateEmailSettingsAsync`) | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateEmailSettingsAsync)); }` |

- [ ] **Step 1: Add `using MSG.BlazorApp.Infrastructure.Common;` to the usings block** (constructor and `ILogger` field are already present — no other constructor changes needed)
- [ ] **Step 2: Replace the 2 catch lines** as shown above
- [ ] **Step 3: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~ParameterServiceTests`** — expect PASS (existing tests already pass `NullLogger<ParameterService>.Instance`, no test file change needed)
- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/ParameterService.cs
git commit -m "fix: route ParameterService's generic exception catches through ServiceExecution"
```

---

### Task 10: Migrate `PermissionService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/PermissionService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/PermissionServiceTests.cs`

Constructor currently `PermissionService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser)` — add `ILogger<PermissionService> logger` as a 3rd parameter.

Catch sites (2 total — confirmed method names):

| Line | Method | Before | After |
|---|---|---|---|
| 41 | `GetRolePermissionsAsync` | `catch (Exception ex) { return ServiceResult<List<FeaturePermissionDto>>.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail<List<FeaturePermissionDto>>(_logger, ex, nameof(GetRolePermissionsAsync)); }` |
| 87 | `SaveRolePermissionsAsync` | `catch (Exception ex) { return ServiceResult.Fail(ex.Message); }` | `catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(SaveRolePermissionsAsync)); }` |

- [ ] **Step 1: Add usings, field, constructor 3rd parameter**
- [ ] **Step 2: Replace both catch lines** exactly as shown in the table above
- [ ] **Step 3: Update test constructor call** — in `PermissionServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` if absent, then change:
```csharp
_sut = new PermissionService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object);
```
to:
```csharp
_sut = new PermissionService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, NullLogger<PermissionService>.Instance);
```
- [ ] **Step 4: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~PermissionServiceTests`** — expect PASS
- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/PermissionService.cs tests/MSG.BlazorApp.Tests/Services/PermissionServiceTests.cs
git commit -m "fix: log exceptions in PermissionService instead of swallowing them"
```

---

### Task 11: Migrate `AuditLogService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/AuditLogService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/AuditLogServiceTests.cs`

Constructor currently `AuditLogService(IDbContextFactory<AppDbContext> dbFactory)` — add `ILogger<AuditLogService> logger` as a 2nd parameter.

- [ ] **Step 1: Add usings and constructor parameter**

Change:
```csharp
public class AuditLogService : IAuditLogService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    public AuditLogService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }
```
to:
```csharp
public class AuditLogService : IAuditLogService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILogger<AuditLogService> _logger;

    public AuditLogService(IDbContextFactory<AppDbContext> dbFactory, ILogger<AuditLogService> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }
```
Add `using Microsoft.Extensions.Logging;` and `using MSG.BlazorApp.Infrastructure.Common;` to the usings block.

- [ ] **Step 2: Replace the single catch site (lines 119-122)**

Change:
```csharp
        catch (Exception ex)
        {
            return ServiceResult<PagedResult<AuditLogDto>>.Fail(ex.Message);
        }
```
to:
```csharp
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<PagedResult<AuditLogDto>>(_logger, ex, nameof(GetAuditLogsAsync));
        }
```

- [ ] **Step 3: Update test constructor call**

In `AuditLogServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` if absent, then change:
```csharp
_sut = new AuditLogService(new TestDbContextFactory(options, currentUser.Object));
```
to:
```csharp
_sut = new AuditLogService(new TestDbContextFactory(options, currentUser.Object), NullLogger<AuditLogService>.Instance);
```

- [ ] **Step 4: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~AuditLogServiceTests`** — expect PASS

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/AuditLogService.cs tests/MSG.BlazorApp.Tests/Services/AuditLogServiceTests.cs
git commit -m "fix: log exceptions in AuditLogService instead of swallowing them"
```

---

### Task 12: Migrate `LogFileService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/LogFileService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/LogFileServiceTests.cs`

Constructor currently `LogFileService(IHostEnvironment env, IConfiguration configuration)` — add `ILogger<LogFileService> logger` as a 3rd parameter.

- [ ] **Step 1: Add usings, field, constructor 3rd parameter**

Change:
```csharp
public partial class LogFileService : ILogFileService
{
    private readonly string _logDirectory;
    private static readonly string[] _levels = ["ERR", "FTL", "WRN", "INF", "DBG", "VRB"];

    [GeneratedRegex(@"^(?<ts>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2}) \[(?<lvl>VRB|DBG|INF|WRN|ERR|FTL)\] (?<msg>.+)$")]
    private static partial Regex EntryStartPattern();

    public LogFileService(IHostEnvironment env, IConfiguration configuration)
    {
        _logDirectory = ResolveLogDirectory(env, configuration);
    }
```
to:
```csharp
public partial class LogFileService : ILogFileService
{
    private readonly string _logDirectory;
    private readonly ILogger<LogFileService> _logger;
    private static readonly string[] _levels = ["ERR", "FTL", "WRN", "INF", "DBG", "VRB"];

    [GeneratedRegex(@"^(?<ts>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2}) \[(?<lvl>VRB|DBG|INF|WRN|ERR|FTL)\] (?<msg>.+)$")]
    private static partial Regex EntryStartPattern();

    public LogFileService(IHostEnvironment env, IConfiguration configuration, ILogger<LogFileService> logger)
    {
        _logDirectory = ResolveLogDirectory(env, configuration);
        _logger = logger;
    }
```
Add `using Microsoft.Extensions.Logging;` and `using MSG.BlazorApp.Infrastructure.Common;` to the usings block.

- [ ] **Step 2: Replace the catch site (lines 67-70)**

Change:
```csharp
        catch (Exception ex)
        {
            return Task.FromResult(ServiceResult<PagedResult<LogEntryDto>>.Fail(ex.Message));
        }
```
to:
```csharp
        catch (Exception ex)
        {
            return Task.FromResult(ServiceExecution.LogAndFail<PagedResult<LogEntryDto>>(_logger, ex, nameof(GetLogEntriesAsync)));
        }
```

- [ ] **Step 3: Update test constructor call**

In `LogFileServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` if absent, then change:
```csharp
_sut = new LogFileService(envMock.Object, config);
```
to:
```csharp
_sut = new LogFileService(envMock.Object, config, NullLogger<LogFileService>.Instance);
```

- [ ] **Step 4: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LogFileServiceTests`** — expect PASS

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/LogFileService.cs tests/MSG.BlazorApp.Tests/Services/LogFileServiceTests.cs
git commit -m "fix: log exceptions in LogFileService instead of swallowing them"
```

---

### Task 13: Add exception containment to `AuthService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/AuthService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/AuthServiceTests.cs`

This service has **no try/catch today** — exceptions from `UserManager`/`SignInManager` propagate raw. Wrap every `ServiceResult`-returning method body; leave `LogoutAsync` (`Task`-returning, not `ServiceResult`) unwrapped — a failure there is caught by the Blazor `ErrorBoundary` added in Task 22.

- [ ] **Step 1: Replace the whole file**

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailJobService _emailJobService;
    private readonly IOptions<EmailSettings> _emailSettings;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailJobService emailJobService,
        IOptions<EmailSettings> emailSettings,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailJobService = emailJobService;
        _emailSettings = emailSettings;
        _logger = logger;
    }

    public async Task<ServiceResult> LoginAsync(LoginRequest request)
    {
        try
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
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(LoginAsync));
        }
    }

    public async Task<ServiceResult<string>> ValidateCredentialsAsync(LoginRequest request)
    {
        try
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
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<string>(_logger, ex, nameof(ValidateCredentialsAsync));
        }
    }

    public async Task<ServiceResult> RegisterAsync(RegisterRequest request)
    {
        try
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
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(RegisterAsync));
        }
    }

    public async Task<ServiceResult> ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        try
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
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(ForgotPasswordAsync));
        }
    }

    public async Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request)
    {
        try
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user is null)
                return ServiceResult.Fail("Invalid request.");

            var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
            if (!result.Succeeded)
                return ServiceResult.Fail("Password reset failed.", result.Errors.Select(e => e.Description));

            return ServiceResult.Ok("Password reset successful.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(ResetPasswordAsync));
        }
    }

    public async Task LogoutAsync() =>
        await _signInManager.SignOutAsync();
}
```

- [ ] **Step 2: Update the test's constructor call**

In `AuthServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` to the usings block, then change:
```csharp
        _sut = new AuthService(
            _userManagerMock.Object,
            _signInManagerMock.Object,
            _emailJobServiceMock.Object,
            emailSettings);
```
to:
```csharp
        _sut = new AuthService(
            _userManagerMock.Object,
            _signInManagerMock.Object,
            _emailJobServiceMock.Object,
            emailSettings,
            NullLogger<AuthService>.Instance);
```

- [ ] **Step 3: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~AuthServiceTests`** — expect PASS

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/AuthService.cs tests/MSG.BlazorApp.Tests/Services/AuthServiceTests.cs
git commit -m "fix: contain and log exceptions in AuthService (previously uncaught)"
```

---

### Task 14: Add exception containment to `UserService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/UserService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/UserServiceTests.cs`

Wrap the 6 public `ServiceResult`-returning methods (`GetAllUsersAsync`, `GetUserByIdAsync`, `CreateUserAsync`, `UpdateUserAsync`, `DeleteUserAsync`, `ToggleActiveAsync`). The private `CanCurrentUserModifyTargetUserAsync` helper stays unwrapped — it's always called from inside an already-wrapped public method, so its exceptions still get caught.

- [ ] **Step 1: Replace the whole file**

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Authorization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Services;

public class UserService : IUserService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailJobService _emailJobService;
    private readonly ICurrentUserService _currentUserService;
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<UserService> _logger;

    public UserService(
        UserManager<ApplicationUser> userManager,
        IEmailJobService emailJobService,
        ICurrentUserService currentUserService,
        IOptions<EmailSettings> emailSettings,
        ILogger<UserService> logger)
    {
        _userManager = userManager;
        _emailJobService = emailJobService;
        _currentUserService = currentUserService;
        _emailSettings = emailSettings.Value;
        _logger = logger;
    }

    public async Task<ServiceResult<List<UserDto>>> GetAllUsersAsync()
    {
        try
        {
            // AsNoTracking prevents the circuit-scoped DbContext from caching entities,
            // which would cause optimistic concurrency failures on later mutations when
            // Identity updates ConcurrencyStamp (e.g. on user login).
            var users = await _userManager.Users.AsNoTracking().ToListAsync();
            var dtos = new List<UserDto>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                dtos.Add(MapToDto(user, roles));
            }
            return ServiceResult<List<UserDto>>.Ok(dtos);
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<List<UserDto>>(_logger, ex, nameof(GetAllUsersAsync));
        }
    }

    public async Task<ServiceResult<UserDto>> GetUserByIdAsync(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return ServiceResult<UserDto>.Fail("User not found.");

            var roles = await _userManager.GetRolesAsync(user);
            return ServiceResult<UserDto>.Ok(MapToDto(user, roles));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<UserDto>(_logger, ex, nameof(GetUserByIdAsync));
        }
    }

    public async Task<ServiceResult> CreateUserAsync(CreateUserRequest request)
    {
        try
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

            var result = await _userManager.CreateAsync(user);
            if (!result.Succeeded)
                return ServiceResult.Fail("Failed to create user.", result.Errors.Select(e => e.Description));

            await _userManager.AddToRoleAsync(user, request.Role);

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var setPasswordUrl = $"{_emailSettings.AppBaseUrl}/reset-password" +
                                 $"?email={Uri.EscapeDataString(user.Email!)}" +
                                 $"&token={Uri.EscapeDataString(token)}";

            var displayName = $"{request.FirstName} {request.LastName}".Trim();
            _emailJobService.EnqueueWelcomeEmail(user.Email!, displayName, "es", setPasswordUrl);

            return ServiceResult.Ok("User created.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(CreateUserAsync));
        }
    }

    public async Task<ServiceResult> UpdateUserAsync(UpdateUserRequest request)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(request.Id);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var roleCheck = await CanCurrentUserModifyTargetUserAsync(user);
            if (!roleCheck.Success)
                return roleCheck;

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
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateUserAsync));
        }
    }

    public async Task<ServiceResult> DeleteUserAsync(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
                return ServiceResult.Fail("Failed to delete user.", result.Errors.Select(e => e.Description));

            return ServiceResult.Ok("User deleted.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteUserAsync));
        }
    }

    public async Task<ServiceResult> ToggleActiveAsync(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var roleCheck = await CanCurrentUserModifyTargetUserAsync(user);
            if (!roleCheck.Success)
                return roleCheck;

            user.IsActive = !user.IsActive;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
                return ServiceResult.Fail("Failed to update user.", result.Errors.Select(e => e.Description));

            return ServiceResult.Ok(user.IsActive ? "User activated." : "User deactivated.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(ToggleActiveAsync));
        }
    }

    private async Task<ServiceResult> CanCurrentUserModifyTargetUserAsync(ApplicationUser targetUser)
    {
        var currentUserId = _currentUserService.UserId;
        if (string.IsNullOrEmpty(currentUserId))
            return ServiceResult.Ok(); // Let auth middleware handle unauthenticated

        // A user can always modify themselves
        if (currentUserId == targetUser.Id)
            return ServiceResult.Ok();

        // Current user roles come from claims (no DB round-trip on shared DbContext)
        var currentLevel = UserRoleLevel.GetLevel(_currentUserService.Roles);

        var targetRoles = await _userManager.GetRolesAsync(targetUser);
        var targetLevel = UserRoleLevel.GetLevel(targetRoles);

        return currentLevel >= targetLevel
            ? ServiceResult.Ok()
            : ServiceResult.Fail("Cannot modify a user with a higher role.");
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

- [ ] **Step 2: Update the test's constructor call**

In `UserServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` to the usings block, then change:
```csharp
        _sut = new UserService(
            _userManagerMock.Object,
            _emailJobMock.Object,
            _currentUserServiceMock.Object,
            emailSettings);
```
to:
```csharp
        _sut = new UserService(
            _userManagerMock.Object,
            _emailJobMock.Object,
            _currentUserServiceMock.Object,
            emailSettings,
            NullLogger<UserService>.Instance);
```

- [ ] **Step 3: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~UserServiceTests`** — expect PASS

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/UserService.cs tests/MSG.BlazorApp.Tests/Services/UserServiceTests.cs
git commit -m "fix: contain and log exceptions in UserService (previously uncaught)"
```

---

### Task 15: Add exception containment to `RoleService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/RoleService.cs`

No existing test file for this service (see Global Constraints) — this task only wraps the 7 public methods and confirms the build succeeds.

- [ ] **Step 1: Replace the whole file**

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Roles;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class RoleService : IRoleService
{
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILogger<RoleService> _logger;

    public RoleService(
        RoleManager<ApplicationRole> roleManager, IDbContextFactory<AppDbContext> dbFactory, ILogger<RoleService> logger)
    {
        _roleManager = roleManager;
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<ServiceResult<List<string>>> GetAllRoleNamesAsync()
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var roles = await db.Roles.Select(r => r.Name!).ToListAsync();
            return ServiceResult<List<string>>.Ok(roles);
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<List<string>>(_logger, ex, nameof(GetAllRoleNamesAsync));
        }
    }

    public async Task<ServiceResult<List<RoleDto>>> GetManageableRolesAsync(CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var roles = await db.Roles
                .AsNoTracking()
                .Where(r => r.NormalizedName != "ADMIN")
                .OrderBy(r => r.Name)
                .Select(r => new RoleDto(r.Id, r.Name!, r.Description))
                .ToListAsync(ct);

            return ServiceResult<List<RoleDto>>.Ok(roles);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<List<RoleDto>>(_logger, ex, nameof(GetManageableRolesAsync));
        }
    }

    public async Task<ServiceResult<List<RoleDto>>> GetAllRolesAsync(CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var roles = await db.Roles
                .AsNoTracking()
                .OrderBy(r => r.Name)
                .Select(r => new RoleDto(r.Id, r.Name!, r.Description))
                .ToListAsync(ct);

            return ServiceResult<List<RoleDto>>.Ok(roles);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<List<RoleDto>>(_logger, ex, nameof(GetAllRolesAsync));
        }
    }

    public async Task<ServiceResult<RoleDto>> GetRoleByIdAsync(string id, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var role = await db.Roles.FindAsync([id], ct);
            if (role is null)
                return ServiceResult<RoleDto>.Fail("Role not found.");

            return ServiceResult<RoleDto>.Ok(new RoleDto(role.Id, role.Name!, role.Description));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<RoleDto>(_logger, ex, nameof(GetRoleByIdAsync));
        }
    }

    public async Task<ServiceResult> CreateRoleAsync(CreateRoleRequest request, CancellationToken ct = default)
    {
        try
        {
            if (await _roleManager.RoleExistsAsync(request.Name))
                return ServiceResult.Fail("A role with that name already exists.");

            var role = new ApplicationRole(request.Name)
            {
                Description = request.Description
            };

            var result = await _roleManager.CreateAsync(role);
            return result.Succeeded
                ? ServiceResult.Ok()
                : ServiceResult.Fail("Failed to create role.", result.Errors.Select(e => e.Description).ToList());
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(CreateRoleAsync));
        }
    }

    public async Task<ServiceResult> UpdateRoleAsync(UpdateRoleRequest request, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);

            var nameTaken = await db.Roles
                .AsNoTracking()
                .AnyAsync(r => r.NormalizedName == request.Name.ToUpperInvariant() && r.Id != request.Id, ct);
            if (nameTaken)
                return ServiceResult.Fail("A role with that name already exists.");

            var role = await _roleManager.FindByIdAsync(request.Id);
            if (role is null)
                return ServiceResult.Fail("Role not found.");

            if (role.NormalizedName == "ADMIN")
                return ServiceResult.Fail("The built-in Admin role cannot be modified.");

            role.Name = request.Name;
            role.NormalizedName = request.Name.ToUpperInvariant();
            role.Description = request.Description;

            var updateResult = await _roleManager.UpdateAsync(role);
            return updateResult.Succeeded
                ? ServiceResult.Ok()
                : ServiceResult.Fail("Failed to update role.", updateResult.Errors.Select(e => e.Description).ToList());
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateRoleAsync));
        }
    }

    public async Task<ServiceResult> DeleteRoleAsync(string id, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);

            var isBuiltIn = await db.Roles
                .AsNoTracking()
                .AnyAsync(r => r.Id == id && r.NormalizedName == "ADMIN", ct);
            if (isBuiltIn)
                return ServiceResult.Fail("The built-in Admin role cannot be deleted.");

            var hasUsers = await db.UserRoles
                .AsNoTracking()
                .AnyAsync(ur => ur.RoleId == id, ct);
            if (hasUsers)
                return ServiceResult.Fail("Cannot delete a role that has related users.");

            var role = await _roleManager.FindByIdAsync(id);
            if (role is null)
                return ServiceResult.Fail("Role not found.");

            var result = await _roleManager.DeleteAsync(role);
            return result.Succeeded
                ? ServiceResult.Ok()
                : ServiceResult.Fail("Failed to delete role.", result.Errors.Select(e => e.Description).ToList());
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteRoleAsync));
        }
    }

    public async Task<ServiceResult<bool>> IsRoleNameTakenAsync(string name, string? excludeId = null, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var normalizedName = name.ToUpperInvariant();
            var exists = await db.Roles
                .AsNoTracking()
                .AnyAsync(r => r.NormalizedName == normalizedName && r.Id != excludeId, ct);

            return ServiceResult<bool>.Ok(exists);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<bool>(_logger, ex, nameof(IsRoleNameTakenAsync));
        }
    }
}
```

(Methods that accept a `CancellationToken` get the `catch (OperationCanceledException) { throw; }` guard, matching the codebase convention elsewhere; `CreateRoleAsync`'s ct parameter is unused by the body today so no cancellation can occur there — no `OperationCanceledException` guard needed for that one specifically.)

- [ ] **Step 2: Run `dotnet build MSG.BlazorApp.slnx`** — expect 0 errors

- [ ] **Step 3: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/RoleService.cs
git commit -m "fix: contain and log exceptions in RoleService (previously uncaught)"
```

---

### Task 16: Add exception containment to `ProfileService`

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Services/ProfileService.cs`
- Modify: `tests/MSG.BlazorApp.Tests/Services/ProfileServiceTests.cs`

Wraps all 5 public methods. `UpdateAvatarAsync` keeps its existing narrow catch around `ProcessAvatarAsync` (a deliberate "unsupported/corrupt image" UX message) but now also logs that specific failure, and gets a new outer catch covering the previously-unguarded file I/O.

- [ ] **Step 1: Replace the whole file**

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;
    private readonly IImageService _imageService;
    private readonly ILogger<ProfileService> _logger;

    private static readonly HashSet<string> AllowedContentTypes =
        ["image/jpeg", "image/png", "image/webp"];

    public ProfileService(
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment env,
        IImageService imageService,
        ILogger<ProfileService> logger)
    {
        _userManager = userManager;
        _env = env;
        _imageService = imageService;
        _logger = logger;
    }

    public async Task<ServiceResult<ProfileDto>> GetProfileAsync(string userId)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return ServiceResult<ProfileDto>.Fail("User not found.");

            var roles = await _userManager.GetRolesAsync(user);
            return ServiceResult<ProfileDto>.Ok(MapToDto(user, roles));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<ProfileDto>(_logger, ex, nameof(GetProfileAsync));
        }
    }

    public async Task<ServiceResult> UpdateProfileAsync(string userId, UpdateProfileRequest request)
    {
        try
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
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateProfileAsync));
        }
    }

    public async Task<ServiceResult> ChangePasswordAsync(string userId, ChangePasswordRequest request)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
            return result.Succeeded
                ? ServiceResult.Ok("Password changed.")
                : ServiceResult.Fail("Failed to change password.", result.Errors.Select(e => e.Description));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(ChangePasswordAsync));
        }
    }

    public async Task<ServiceResult<string>> UpdateAvatarAsync(
        string userId, Stream imageStream, string fileName, string contentType)
    {
        if (!AllowedContentTypes.Contains(contentType))
            return ServiceResult<string>.Fail("Unsupported image type. Use JPEG, PNG, or WebP.");

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult<string>.Fail("User not found.");

        try
        {
            Stream processedStream;
            try
            {
                processedStream = await _imageService.ProcessAvatarAsync(imageStream);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to process avatar image for user {UserId}", userId);
                return ServiceResult<string>.Fail("Could not process the image. Please try a different file.");
            }

            await using var _ = processedStream;

            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "avatars");
            Directory.CreateDirectory(uploadsDir);

            // Remove any previous avatar file (may have a different extension)
            foreach (var old in Directory.GetFiles(uploadsDir, $"{userId}.*"))
                File.Delete(old);

            var savedFile = $"{userId}.webp";
            await using (var fs = File.Create(Path.Combine(uploadsDir, savedFile)))
                await processedStream.CopyToAsync(fs);

            var relativeUrl = $"/uploads/avatars/{savedFile}?v={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
            user.Avatar = relativeUrl;

            var result = await _userManager.UpdateAsync(user);
            return result.Succeeded
                ? ServiceResult<string>.Ok(relativeUrl, "Avatar updated.")
                : ServiceResult<string>.Fail("Failed to save avatar.", result.Errors.Select(e => e.Description));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<string>(_logger, ex, nameof(UpdateAvatarAsync));
        }
    }

    public async Task<ServiceResult> UpdateSettingsAsync(string userId, UpdateSettingsRequest request)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var dto = new UserSettingsDto
            {
                Theme            = request.Theme,
                IsDarkMode       = request.IsDarkMode,
                SnackbarPosition = request.SnackbarPosition,
                FontFamily       = request.FontFamily,
                CultureCode      = request.CultureCode
            };

            user.UserSettings = UserSettingsSerializer.Serialize(dto);

            var result = await _userManager.UpdateAsync(user);
            return result.Succeeded
                ? ServiceResult.Ok("Settings updated.")
                : ServiceResult.Fail("Failed to update settings.", result.Errors.Select(e => e.Description));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateSettingsAsync));
        }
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
        CreatedAt = user.CreatedAt,
        Settings = user.UserSettings is not null
            ? UserSettingsSerializer.Deserialize(user.UserSettings)
            : null
    };
}
```

- [ ] **Step 2: Update the test's constructor call**

In `ProfileServiceTests.cs`, add `using Microsoft.Extensions.Logging.Abstractions;` to the usings block, then change:
```csharp
        _sut = new ProfileService(_userManager.Object, _env.Object, _imageService.Object);
```
to:
```csharp
        _sut = new ProfileService(_userManager.Object, _env.Object, _imageService.Object, NullLogger<ProfileService>.Instance);
```

- [ ] **Step 3: Run `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~ProfileServiceTests`** — expect PASS

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Services/ProfileService.cs tests/MSG.BlazorApp.Tests/Services/ProfileServiceTests.cs
git commit -m "fix: contain and log exceptions in ProfileService (previously partially uncaught)"
```

---

### Task 17: Hangfire failed-job logging filter

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Jobs/LogFailedJobsFilter.cs`
- Create: `tests/MSG.BlazorApp.Tests/Jobs/LogFailedJobsFilterTests.cs`
- Modify: `src/MSG.BlazorApp.Web/Program.cs`
- Modify: `src/MSG.BlazorApp.Api/Program.cs`

**Interfaces:**
- Produces: `LogFailedJobsFilter(ILogger<LogFailedJobsFilter> logger)` implementing `Hangfire.States.IElectStateFilter`.

- [ ] **Step 1: Write the failing test**

```csharp
using FluentAssertions;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using Moq;
using MSG.BlazorApp.Infrastructure.Jobs;

namespace MSG.BlazorApp.Tests.Jobs;

public class LogFailedJobsFilterTests
{
    [Fact]
    public void OnStateElection_LogsError_WhenCandidateStateIsFailed()
    {
        var logger = new Mock<ILogger<LogFailedJobsFilter>>();
        var sut = new LogFailedJobsFilter(logger.Object);
        var ex = new InvalidOperationException("job blew up");
        var failedState = new FailedState(ex);

        var backgroundJob = new BackgroundJob("job-1", Job.FromExpression(() => DummyMethod()), DateTime.UtcNow);
        var connection = new Mock<IStorageConnection>();
        var context = new ElectStateContext(
            new ApplyStateContext(connection.Object, backgroundJob, failedState, null),
            null!);

        sut.OnStateElection(context);

        logger.Verify(l => l.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            ex,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public void OnStateElection_DoesNothing_WhenCandidateStateIsNotFailed()
    {
        var logger = new Mock<ILogger<LogFailedJobsFilter>>();
        var sut = new LogFailedJobsFilter(logger.Object);
        var succeededState = new SucceededState(null, 0, 0);

        var backgroundJob = new BackgroundJob("job-2", Job.FromExpression(() => DummyMethod()), DateTime.UtcNow);
        var connection = new Mock<IStorageConnection>();
        var context = new ElectStateContext(
            new ApplyStateContext(connection.Object, backgroundJob, succeededState, null),
            null!);

        sut.OnStateElection(context);

        logger.Verify(l => l.Log(
            It.IsAny<LogLevel>(),
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Never);
    }

    public static void DummyMethod() { }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LogFailedJobsFilterTests`
Expected: FAIL (compile error — `LogFailedJobsFilter` doesn't exist yet)

- [ ] **Step 3: Implement `LogFailedJobsFilter`**

```csharp
using Hangfire.States;
using Microsoft.Extensions.Logging;

namespace MSG.BlazorApp.Infrastructure.Jobs;

public class LogFailedJobsFilter : IElectStateFilter
{
    private readonly ILogger<LogFailedJobsFilter> _logger;

    public LogFailedJobsFilter(ILogger<LogFailedJobsFilter> logger)
    {
        _logger = logger;
    }

    public void OnStateElection(ElectStateContext context)
    {
        if (context.CandidateState is not FailedState failedState)
            return;

        _logger.LogError(
            failedState.Exception,
            "Background job {JobId} ({Method}) failed",
            context.BackgroundJob.Id,
            context.BackgroundJob.Job.Method.Name);
    }
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~LogFailedJobsFilterTests`
Expected: PASS (2 tests)

- [ ] **Step 5: Register the filter globally in both hosts**

In `src/MSG.BlazorApp.Web/Program.cs`, add `using Hangfire.States;` to the usings block and, right after the existing `RecurringJobsSetup.RegisterAll(recurringJobs);` line, add:
```csharp
    GlobalJobFilters.Filters.Add(new LogFailedJobsFilter(app.Services.GetRequiredService<ILogger<LogFailedJobsFilter>>()));
```
(`Hangfire` and `MSG.BlazorApp.Infrastructure.Jobs` are already imported in this file.)

In `src/MSG.BlazorApp.Api/Program.cs`, add `using Hangfire;`, `using Hangfire.States;`, and `using MSG.BlazorApp.Infrastructure.Jobs;` to the usings block, and right after `var app = builder.Build();`, add:
```csharp
GlobalJobFilters.Filters.Add(new LogFailedJobsFilter(app.Services.GetRequiredService<ILogger<LogFailedJobsFilter>>()));
```

- [ ] **Step 6: Build both hosts**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: 0 errors

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Jobs/LogFailedJobsFilter.cs tests/MSG.BlazorApp.Tests/Jobs/LogFailedJobsFilterTests.cs src/MSG.BlazorApp.Web/Program.cs src/MSG.BlazorApp.Api/Program.cs
git commit -m "feat: log every Hangfire job failure to Serilog via a global IElectStateFilter"
```

---

### Task 18: Serilog configuration fixes

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`
- Modify: `src/MSG.BlazorApp.Web/appsettings.json`
- Modify: `src/MSG.BlazorApp.Api/appsettings.json`

- [ ] **Step 1: Add the missing enricher package**

In `MSG.BlazorApp.Infrastructure.csproj`, change:
```xml
    <PackageReference Include="Serilog.AspNetCore" Version="10.0.0" />
    <PackageReference Include="Serilog.Settings.Configuration" Version="10.0.1" />
    <PackageReference Include="Serilog.Sinks.File" Version="7.0.0" />
```
to:
```xml
    <PackageReference Include="Serilog.AspNetCore" Version="10.0.0" />
    <PackageReference Include="Serilog.Enrichers.Environment" Version="3.0.1" />
    <PackageReference Include="Serilog.Settings.Configuration" Version="10.0.1" />
    <PackageReference Include="Serilog.Sinks.File" Version="7.0.0" />
```

- [ ] **Step 2: Restore packages**

Run: `dotnet restore MSG.BlazorApp.slnx`
Expected: restore succeeds; `Serilog.Enrichers.Environment` resolves (check `obj/project.assets.json` under Infrastructure if unsure)

- [ ] **Step 3: Fix the production log-level floor**

In `src/MSG.BlazorApp.Web/appsettings.json`, change:
```json
    "MinimumLevel": {
      "Default": "Error",
```
to:
```json
    "MinimumLevel": {
      "Default": "Warning",
```

In `src/MSG.BlazorApp.Api/appsettings.json`, change:
```json
    "MinimumLevel": {
      "Default": "Error",
```
to:
```json
    "MinimumLevel": {
      "Default": "Warning",
```

- [ ] **Step 4: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: 0 errors

- [ ] **Step 5: Manual verification**

Run `dotnet run --project src/MSG.BlazorApp.Web`, confirm startup log lines still show `MachineName` in the console output (enricher resolved, no startup crash), then stop the app.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj src/MSG.BlazorApp.Web/appsettings.json src/MSG.BlazorApp.Api/appsettings.json
git commit -m "fix: add missing Serilog.Enrichers.Environment package and raise prod log floor to Warning"
```

---

### Task 19: HTTP correlation ID

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Logging/CorrelationIdMiddlewareExtensions.cs`
- Modify: `src/MSG.BlazorApp.Web/Program.cs`
- Modify: `src/MSG.BlazorApp.Api/Program.cs`

**Interfaces:**
- Produces: `IApplicationBuilder.UseCorrelationId()` extension method.

- [ ] **Step 1: Implement the extension**

```csharp
using Microsoft.AspNetCore.Builder;
using Serilog.Context;

namespace MSG.BlazorApp.Infrastructure.Logging;

public static class CorrelationIdMiddlewareExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            using (LogContext.PushProperty("CorrelationId", context.TraceIdentifier))
            {
                await next();
            }
        });
}
```

- [ ] **Step 2: Wire it into the Web host**

In `src/MSG.BlazorApp.Web/Program.cs`, add `using MSG.BlazorApp.Infrastructure.Logging;` to the usings block, then change:
```csharp
    app.UseHttpsRedirection();
    app.UseStaticFiles();
    app.UseAuthentication();
```
to:
```csharp
    app.UseHttpsRedirection();
    app.UseCorrelationId();
    app.UseStaticFiles();
    app.UseAuthentication();
```

- [ ] **Step 3: Wire it into the API host**

In `src/MSG.BlazorApp.Api/Program.cs`, add `using MSG.BlazorApp.Infrastructure.Logging;` to the usings block, then change:
```csharp
    app.UseHttpsRedirection();

    if (app.Environment.IsDevelopment())
```
to:
```csharp
    app.UseHttpsRedirection();
    app.UseCorrelationId();

    if (app.Environment.IsDevelopment())
```

- [ ] **Step 4: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: 0 errors

- [ ] **Step 5: Manual verification**

Run `dotnet run --project src/MSG.BlazorApp.Web`, make a request, and confirm the `UseSerilogRequestLogging` line in the console for that request carries a `CorrelationId` property (visible via the structured console output or by temporarily switching the Console sink to `outputTemplate` including `{Properties}`).

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Logging/CorrelationIdMiddlewareExtensions.cs src/MSG.BlazorApp.Web/Program.cs src/MSG.BlazorApp.Api/Program.cs
git commit -m "feat: push HttpContext.TraceIdentifier into Serilog LogContext as CorrelationId"
```

---

### Task 20: API global exception handler

**Files:**
- Create: `src/MSG.BlazorApp.Api/GlobalExceptionHandler.cs`
- Create: `tests/MSG.BlazorApp.Tests/Api/GlobalExceptionHandlerTests.cs`
- Modify: `src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Api/Program.cs`

**Interfaces:**
- Produces: `GlobalExceptionHandler` implementing `Microsoft.AspNetCore.Diagnostics.IExceptionHandler`.

- [ ] **Step 1: Write the failing test**

```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using MSG.BlazorApp.Api;

namespace MSG.BlazorApp.Tests.Api;

public class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task TryHandleAsync_LogsExceptionAndReturnsProblemDetails()
    {
        var logger = new Mock<ILogger<GlobalExceptionHandler>>();
        var sut = new GlobalExceptionHandler(logger.Object);
        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();
        var ex = new InvalidOperationException("boom");

        var handled = await sut.TryHandleAsync(httpContext, ex, CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(500);
        logger.Verify(l => l.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            ex,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~GlobalExceptionHandlerTests`
Expected: FAIL (compile error — `GlobalExceptionHandler` doesn't exist yet)

- [ ] **Step 3: Implement `GlobalExceptionHandler`**

```csharp
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MSG.BlazorApp.Api;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Unhandled exception processing {Method} {Path}",
            httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.6.1"
        }, cancellationToken);

        return true;
    }
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test MSG.BlazorApp.slnx --filter FullyQualifiedName~GlobalExceptionHandlerTests`
Expected: PASS

- [ ] **Step 5: Register it**

In `src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs`, add `using MSG.BlazorApp.Api;` to the usings block (or reference by full name since it's in the same project's root namespace — `MSG.BlazorApp.Api` is already the project's default namespace, no using needed), and change:
```csharp
        services.AddAuthorization();
        services.AddControllers();
```
to:
```csharp
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        services.AddAuthorization();
        services.AddControllers();
```

In `src/MSG.BlazorApp.Api/Program.cs`, change:
```csharp
    app.UseHttpsRedirection();
    app.UseCorrelationId();
```
to:
```csharp
    app.UseExceptionHandler();
    app.UseHttpsRedirection();
    app.UseCorrelationId();
```

- [ ] **Step 6: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: 0 errors

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Api/GlobalExceptionHandler.cs tests/MSG.BlazorApp.Tests/Api/GlobalExceptionHandlerTests.cs src/MSG.BlazorApp.Api/Extensions/ApiServiceExtensions.cs src/MSG.BlazorApp.Api/Program.cs
git commit -m "feat: add global IExceptionHandler + ProblemDetails to the API project"
```

---

### Task 21: Fix the Web project's dangling `/Error` handler

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Error.razor`

- [ ] **Step 1: Create the error page**

```razor
@page "/Error"
@inject IStringLocalizer<SharedResource> L

<AppPageTitle Title="@L["Errors.SomethingWentWrongTitle"]" />

<MudContainer MaxWidth="MaxWidth.Small" Class="mt-16 d-flex justify-center">
    <MudPaper Class="pa-8 d-flex flex-column align-center" Elevation="2">
        <MudIcon Icon="@Icons.Material.Filled.ErrorOutline" Color="Color.Error" Style="font-size: 3rem;" Class="mb-4" />
        <MudText Typo="Typo.h5" Class="mb-2">@L["Errors.SomethingWentWrongTitle"]</MudText>
        <MudText Typo="Typo.body1" Class="mb-4" Align="Align.Center">@L["Errors.SomethingWentWrong"]</MudText>
        <MudButton Variant="Variant.Filled" Color="Color.Primary" Href="/" Class="mt-2">
            @L["Common.GoHome"]
        </MudButton>
    </MudPaper>
</MudContainer>

@code {
}
```

(Uses `Errors.SomethingWentWrongTitle` / `Errors.SomethingWentWrong` resx keys added in Task 22, and the existing `Common.GoHome` key if present — if it isn't, add it alongside the Task 22 resx edits with the value `"Ir al inicio"` / `"Go home"`.)

- [ ] **Step 2: Check whether `Common.GoHome` already exists**

Run a search for `Common.GoHome` in `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`. If missing, add it in both `SharedResource.resx` and `SharedResource.en-US.resx` in Task 22's resx edit step (values: `"Ir al inicio"` / `"Go home"`).

- [ ] **Step 3: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: 0 errors (resx keys are added in Task 22 — if this task is executed before Task 22, the page will render placeholder `[Errors.SomethingWentWrongTitle]`-style text at runtime, which is acceptable since these are separate commits; the build itself does not fail on a missing resx key)

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Error.razor
git commit -m "fix: add the /Error page that UseExceptionHandler(\"/Error\") already pointed at"
```

---

### Task 22: Blazor `ErrorBoundary` + fallback UI

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Shared/ErrorFallback.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/AdminLayout.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Routes.razor`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`

- [ ] **Step 1: Add resx keys**

In `SharedResource.resx`, change:
```xml
  <data name="Errors.PageNotFound" xml:space="preserve">
    <value>La página que buscas no existe.</value>
  </data>
```
to:
```xml
  <data name="Errors.PageNotFound" xml:space="preserve">
    <value>La página que buscas no existe.</value>
  </data>
  <data name="Errors.SomethingWentWrongTitle" xml:space="preserve">
    <value>Algo salió mal</value>
  </data>
  <data name="Errors.SomethingWentWrong" xml:space="preserve">
    <value>Ocurrió un error inesperado. Por favor, recarga la página.</value>
  </data>
  <data name="Common.ReloadPage" xml:space="preserve">
    <value>Recargar página</value>
  </data>
  <data name="Common.GoHome" xml:space="preserve">
    <value>Ir al inicio</value>
  </data>
```

In `SharedResource.en-US.resx`, change:
```xml
  <data name="Errors.PageNotFound" xml:space="preserve">
    <value>Page not found.</value>
  </data>
```
to:
```xml
  <data name="Errors.PageNotFound" xml:space="preserve">
    <value>Page not found.</value>
  </data>
  <data name="Errors.SomethingWentWrongTitle" xml:space="preserve">
    <value>Something went wrong</value>
  </data>
  <data name="Errors.SomethingWentWrong" xml:space="preserve">
    <value>An unexpected error occurred. Please reload the page.</value>
  </data>
  <data name="Common.ReloadPage" xml:space="preserve">
    <value>Reload page</value>
  </data>
  <data name="Common.GoHome" xml:space="preserve">
    <value>Go home</value>
  </data>
```

(Skip the `Common.GoHome` addition here if Task 21's Step 2 found it already exists.)

- [ ] **Step 2: Create the shared fallback component**

```razor
@inject IStringLocalizer<SharedResource> L

<MudContainer MaxWidth="MaxWidth.Small" Class="mt-16 d-flex justify-center">
    <MudPaper Class="pa-8 d-flex flex-column align-center" Elevation="2">
        <MudIcon Icon="@Icons.Material.Filled.ErrorOutline" Color="Color.Error" Style="font-size: 3rem;" Class="mb-4" />
        <MudText Typo="Typo.h5" Class="mb-2">@L["Errors.SomethingWentWrongTitle"]</MudText>
        <MudText Typo="Typo.body1" Class="mb-4" Align="Align.Center">@L["Errors.SomethingWentWrong"]</MudText>
        <MudButton Variant="Variant.Filled" Color="Color.Primary" OnClick="Reload" Class="mt-2">
            @L["Common.ReloadPage"]
        </MudButton>
    </MudPaper>
</MudContainer>

@code {
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private void Reload() => Navigation.NavigateTo(Navigation.Uri, forceLoad: true);
}
```

Save as `src/MSG.BlazorApp.Web/Components/Shared/ErrorFallback.razor`. No code-behind file needed — this component's only logic is the one-line `Reload` handler, consistent with other simple shared components in this codebase that keep trivial `@code` blocks inline (check `AppPageTitle.razor` for precedent before deciding; if the codebase convention is strictly no inline `@code`, split `Reload` into `ErrorFallback.razor.cs` instead, following the `Code-Behind Pattern` in CLAUDE.md).

- [ ] **Step 3: Wrap `@Body` in `AdminLayout.razor`**

Change:
```razor
    <MudMainContent>
        <MudContainer MaxWidth="MaxWidth.ExtraLarge" Class="mt-4 mb-4">
            @Body
        </MudContainer>
    </MudMainContent>
```
to:
```razor
    <MudMainContent>
        <MudContainer MaxWidth="MaxWidth.ExtraLarge" Class="mt-4 mb-4">
            <ErrorBoundary>
                <ChildContent>
                    @Body
                </ChildContent>
                <ErrorContent>
                    <ErrorFallback />
                </ErrorContent>
            </ErrorBoundary>
        </MudContainer>
    </MudMainContent>
```

- [ ] **Step 4: Wrap `<Found>`'s content in `Routes.razor`**

Change:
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
```
to:
```razor
<Router AppAssembly="typeof(App).Assembly">
    <Found Context="routeData">
        <ErrorBoundary>
            <ChildContent>
                <AuthorizeRouteView RouteData="routeData" DefaultLayout="typeof(AdminLayout)">
                    <NotAuthorized>
                        <RedirectToLogin />
                    </NotAuthorized>
                    <Authorizing>
                        <MudProgressCircular Indeterminate="true" Color="Color.Primary" />
                    </Authorizing>
                </AuthorizeRouteView>
                <FocusOnNavigate RouteData="routeData" Selector="h1" />
            </ChildContent>
            <ErrorContent>
                <LayoutView Layout="typeof(AdminLayout)">
                    <ErrorFallback />
                </LayoutView>
            </ErrorContent>
        </ErrorBoundary>
    </Found>
```

(This outer boundary covers exceptions thrown before `AdminLayout`'s own boundary from Step 3 is even mounted — e.g. during `AuthorizeRouteView`'s own initialization on pre-login pages. Having both is intentional, not redundant: whichever boundary is closer to the failure catches it first.)

- [ ] **Step 5: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: 0 errors

- [ ] **Step 6: Manual verification**

Run `dotnet run --project src/MSG.BlazorApp.Web`. Temporarily add `throw new InvalidOperationException("test");` to the top of any page's `OnInitialized`, load that page, confirm the "Algo salió mal" / "Something went wrong" card renders instead of a dead circuit, then remove the temporary throw.

- [ ] **Step 7: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Shared/ErrorFallback.razor src/MSG.BlazorApp.Web/Components/Layout/AdminLayout.razor src/MSG.BlazorApp.Web/Components/Routes.razor src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
git commit -m "feat: add global Blazor ErrorBoundary with a localized reload fallback"
```

---

### Task 23: `blazor-error-ui` disconnect banner

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/App.razor`
- Modify: `src/MSG.BlazorApp.Web/wwwroot/app.css`

- [ ] **Step 1: Add the banner markup to `App.razor`**

Change:
```razor
<body>
    <Routes @rendermode="new InteractiveServerRenderMode(prerender: false)" />
    <script src="_content/MudBlazor/MudBlazor.min.js"></script>
```
to:
```razor
<body>
    <Routes @rendermode="new InteractiveServerRenderMode(prerender: false)" />
    <div id="blazor-error-ui">
        An error has occurred. This app may no longer respond until reloaded.
        <a href="" class="reload">Reload</a>
        <span class="dismiss">🗙</span>
    </div>
    <script src="_content/MudBlazor/MudBlazor.min.js"></script>
```

- [ ] **Step 2: Append the standard styling to `app.css`**

Read the current end of `src/MSG.BlazorApp.Web/wwwroot/app.css` first, then append:
```css
#blazor-error-ui {
    background: lightyellow;
    bottom: 0;
    box-shadow: 0 -1px 2px rgba(0, 0, 0, 0.2);
    display: none;
    left: 0;
    padding: 0.6rem 1.25rem 0.7rem 1.25rem;
    position: fixed;
    width: 100%;
    z-index: 1000;
}

#blazor-error-ui .dismiss {
    cursor: pointer;
    position: absolute;
    right: 0.75rem;
    top: 0.5rem;
}
```

- [ ] **Step 3: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: 0 errors

- [ ] **Step 4: Manual verification**

Run the app, open dev tools, stop the SignalR connection (or stop the app process while a page is open), confirm the yellow banner appears at the bottom of the page.

- [ ] **Step 5: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/App.razor src/MSG.BlazorApp.Web/wwwroot/app.css
git commit -m "feat: add the blazor-error-ui disconnect banner (was missing from the template)"
```

---

### Task 24: Final full verification

**Files:** none (verification only)

- [ ] **Step 1: Full build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: 0 errors, 0 warnings introduced by this plan's changes

- [ ] **Step 2: Full test run**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: all tests pass, including the new `ServiceExecutionTests`, `LogFailedJobsFilterTests`, and `GlobalExceptionHandlerTests`

- [ ] **Step 3: Manual smoke test**

Run `dotnet run --project src/MSG.BlazorApp.Web`, log in as `admin@msgapp.com` / `Admin@123456`, and exercise: one CRUD list page (e.g. Currencies), the Parameters/Email settings page, and the Users page — confirm no regressions in normal (non-error) operation.

- [ ] **Step 4: Report results**

Summarize build + test output per the project's "test after every feature" convention.
