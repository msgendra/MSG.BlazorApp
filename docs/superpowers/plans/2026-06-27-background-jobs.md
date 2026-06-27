# Background Jobs Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add Hangfire background job infrastructure — fire-and-forget, delayed, and recurring jobs — with a PostgreSQL-backed store and an admin-gated dashboard at `/jobs`.

**Architecture:** Hangfire runs as an `IHostedService` inside the Web app. `IBackgroundJobService` in the Application layer is the only abstraction callers use; `HangfireBackgroundJobService` in Infrastructure delegates to Hangfire's DI-registered clients. Jobs are persisted to the existing PostgreSQL database under a dedicated `hangfire` schema (auto-created by Hangfire — no EF migration needed). The dashboard at `/jobs` is gated by `HangfireDashboardAuthFilter`, which checks the ASP.NET Core `Admin` role.

**Tech Stack:** .NET 10, Hangfire.AspNetCore, Hangfire.PostgreSql (community), Npgsql, xUnit, Moq, FluentAssertions

## Global Constraints

- Target framework: `net10.0`, `Nullable=enable`, `ImplicitUsings=enable`
- Clean Architecture dependency rule: `Domain ← Contracts ← Application ← Infrastructure ← Web`
- Hangfire NuGet packages confined to `Infrastructure` and `Web` — no other layer references Hangfire directly
- All infrastructure services registered inside `InfrastructureServiceExtensions.AddInfrastructureServices()`
- Localization: all user-facing strings must have keys in both `SharedResource.resx` (Spanish, default) and `SharedResource.en-US.resx`
- MudBlazor 9.x: use `Match="NavLinkMatch.Prefix"` on `MudNavLink`
- Terminal commands: never chain with `&&`, `;`, `||`, or `|` — use separate steps

---

## File Map

**Create:**
| File | Responsibility |
|---|---|
| `src/MSG.BlazorApp.Application/Interfaces/IBackgroundJobService.cs` | Abstraction callers depend on; no Hangfire references |
| `src/MSG.BlazorApp.Infrastructure/Services/HangfireBackgroundJobService.cs` | Thin delegation to `IBackgroundJobClient` / `IRecurringJobManager` |
| `src/MSG.BlazorApp.Infrastructure/Services/HangfireDashboardAuthFilter.cs` | Gates the dashboard to authenticated Admins |
| `src/MSG.BlazorApp.Infrastructure/Jobs/RecurringJobsSetup.cs` | Central registry for all CRON job registrations |
| `tests/MSG.BlazorApp.Tests/Services/HangfireBackgroundJobServiceTests.cs` | Unit tests for the service wrapper |
| `tests/MSG.BlazorApp.Tests/Services/HangfireDashboardAuthFilterTests.cs` | Unit tests for the auth filter |

**Modify:**
| File | Change |
|---|---|
| `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj` | Add `Hangfire.AspNetCore` + `Hangfire.PostgreSql` |
| `src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj` | Add `Hangfire.AspNetCore` |
| `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` | Register Hangfire storage, server, and `IBackgroundJobService` |
| `src/MSG.BlazorApp.Web/Program.cs` | Add dashboard middleware + recurring jobs bootstrap call |
| `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor` | Add Jobs nav link inside existing Admin `AuthorizeView` |
| `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx` | Add `Nav.Jobs = "Trabajos"` |
| `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx` | Add `Nav.Jobs = "Jobs"` |
| `src/MSG.BlazorApp.Web/appsettings.json` | Add `Hangfire` config section |

---

### Task 1: NuGet Packages + IBackgroundJobService Interface

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj`
- Modify: `src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj`
- Create: `src/MSG.BlazorApp.Application/Interfaces/IBackgroundJobService.cs`

**Interfaces:**
- Produces: `IBackgroundJobService` with `Enqueue<T>`, `Schedule<T>` (×2 overloads), `AddOrUpdateRecurring<T>`, `RemoveRecurringIfExists`

- [ ] **Step 1: Add Hangfire packages to Infrastructure**

Run:
```
dotnet add src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj package Hangfire.AspNetCore
```
Then:
```
dotnet add src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj package Hangfire.PostgreSql
```

- [ ] **Step 2: Add Hangfire.AspNetCore to Web**

Run:
```
dotnet add src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj package Hangfire.AspNetCore
```

- [ ] **Step 3: Create IBackgroundJobService**

Create `src/MSG.BlazorApp.Application/Interfaces/IBackgroundJobService.cs`:

```csharp
using System.Linq.Expressions;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IBackgroundJobService
{
    string Enqueue<T>(Expression<Func<T, Task>> methodCall);
    string Schedule<T>(Expression<Func<T, Task>> methodCall, TimeSpan delay);
    string Schedule<T>(Expression<Func<T, Task>> methodCall, DateTimeOffset enqueueAt);
    void AddOrUpdateRecurring<T>(string jobId, Expression<Func<T, Task>> methodCall, string cronExpression);
    void RemoveRecurringIfExists(string jobId);
}
```

- [ ] **Step 4: Build to verify packages resolve**

Run:
```
dotnet build MSG.BlazorApp.slnx
```
Expected: `Build succeeded. 0 Error(s).`

- [ ] **Step 5: Commit**

Run:
```
git add src/MSG.BlazorApp.Application/Interfaces/IBackgroundJobService.cs src/MSG.BlazorApp.Infrastructure/MSG.BlazorApp.Infrastructure.csproj src/MSG.BlazorApp.Web/MSG.BlazorApp.Web.csproj
```
Then:
```
git commit -m "feat(jobs): add IBackgroundJobService interface and Hangfire NuGet packages"
```

---

### Task 2: HangfireBackgroundJobService (TDD)

**Files:**
- Create: `tests/MSG.BlazorApp.Tests/Services/HangfireBackgroundJobServiceTests.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Services/HangfireBackgroundJobService.cs`

**Interfaces:**
- Consumes: `IBackgroundJobService` (Task 1), `Hangfire.IBackgroundJobClient`, `Hangfire.IRecurringJobManager`
- Produces: `HangfireBackgroundJobService : IBackgroundJobService`

**How Hangfire's interfaces work:** `IBackgroundJobClient` has one method — `string Create(Job job, IState state)`. The extension methods `Enqueue<T>()` and `Schedule<T>()` in `Hangfire.BackgroundJobClientExtensions` call `Create` internally. `IRecurringJobManager` has `AddOrUpdate(string, Job, string, RecurringJobOptions)` and `RemoveIfExists(string)`. The extension `AddOrUpdate<T>(string, Expression<Func<T,Task>>, string)` calls the underlying `AddOrUpdate` method. Tests verify calls to these underlying interface methods.

- [ ] **Step 1: Write failing tests**

Create `tests/MSG.BlazorApp.Tests/Services/HangfireBackgroundJobServiceTests.cs`:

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

        var jobId = _sut.Enqueue<IEmailSender>(x => x.SendEmailAsync("a@b.com", "Subject", "Body"));

        jobId.Should().Be("job-1");
        _client.Verify(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once);
    }

    [Fact]
    public void Schedule_WithTimeSpan_DelegatesToBackgroundJobClient()
    {
        _client
            .Setup(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()))
            .Returns("job-2");

        var jobId = _sut.Schedule<IEmailSender>(
            x => x.SendEmailAsync("a@b.com", "Subject", "Body"),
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

        var jobId = _sut.Schedule<IEmailSender>(
            x => x.SendEmailAsync("a@b.com", "Subject", "Body"),
            DateTimeOffset.UtcNow.AddHours(1));

        jobId.Should().Be("job-3");
        _client.Verify(c => c.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once);
    }

    [Fact]
    public void AddOrUpdateRecurring_DelegatesToRecurringJobManager()
    {
        var cron = Cron.Daily();

        _sut.AddOrUpdateRecurring<IEmailSender>(
            "test-job",
            x => x.SendEmailAsync("a@b.com", "Subject", "Body"),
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

- [ ] **Step 2: Run tests — expect compile error**

Run:
```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~HangfireBackgroundJobServiceTests"
```
Expected: Compile error — `HangfireBackgroundJobService` does not exist.

- [ ] **Step 3: Implement HangfireBackgroundJobService**

Create `src/MSG.BlazorApp.Infrastructure/Services/HangfireBackgroundJobService.cs`:

```csharp
using System.Linq.Expressions;
using Hangfire;
using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Services;

public class HangfireBackgroundJobService : IBackgroundJobService
{
    private readonly IBackgroundJobClient _client;
    private readonly IRecurringJobManager _recurring;

    public HangfireBackgroundJobService(IBackgroundJobClient client, IRecurringJobManager recurring)
    {
        _client = client;
        _recurring = recurring;
    }

    public string Enqueue<T>(Expression<Func<T, Task>> methodCall)
        => _client.Enqueue(methodCall);

    public string Schedule<T>(Expression<Func<T, Task>> methodCall, TimeSpan delay)
        => _client.Schedule(methodCall, delay);

    public string Schedule<T>(Expression<Func<T, Task>> methodCall, DateTimeOffset enqueueAt)
        => _client.Schedule(methodCall, enqueueAt);

    public void AddOrUpdateRecurring<T>(string jobId, Expression<Func<T, Task>> methodCall, string cronExpression)
        => _recurring.AddOrUpdate(jobId, methodCall, cronExpression);

    public void RemoveRecurringIfExists(string jobId)
        => _recurring.RemoveIfExists(jobId);
}
```

- [ ] **Step 4: Run tests — expect all pass**

Run:
```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~HangfireBackgroundJobServiceTests"
```
Expected: `5 passed, 0 failed`.

- [ ] **Step 5: Commit**

Run:
```
git add src/MSG.BlazorApp.Infrastructure/Services/HangfireBackgroundJobService.cs tests/MSG.BlazorApp.Tests/Services/HangfireBackgroundJobServiceTests.cs
```
Then:
```
git commit -m "feat(jobs): add HangfireBackgroundJobService with unit tests"
```

---

### Task 3: HangfireDashboardAuthFilter (TDD)

**Files:**
- Create: `tests/MSG.BlazorApp.Tests/Services/HangfireDashboardAuthFilterTests.cs`
- Create: `src/MSG.BlazorApp.Infrastructure/Services/HangfireDashboardAuthFilter.cs`

**Interfaces:**
- Produces: `HangfireDashboardAuthFilter : IDashboardAuthorizationFilter`; `internal static bool AuthorizeHttpContext(HttpContext)` extracted for direct unit testing (avoids complex `DashboardContext` mocking)

**Note:** `DashboardContext` is abstract and `GetHttpContext()` is an extension method — both make Moq-based mocking impractical. The filter exposes `AuthorizeHttpContext` as an `internal static` method so tests use `DefaultHttpContext` directly. `DefaultHttpContext` is available through the transitive ASP.NET Core reference that comes via Infrastructure. If the test project gets a `DefaultHttpContext not found` compile error, add `<FrameworkReference Include="Microsoft.AspNetCore.App" />` to `tests/MSG.BlazorApp.Tests/MSG.BlazorApp.Tests.csproj`.

- [ ] **Step 1: Write failing tests**

Create `tests/MSG.BlazorApp.Tests/Services/HangfireDashboardAuthFilterTests.cs`:

```csharp
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using MSG.BlazorApp.Infrastructure.Services;
using System.Security.Claims;

namespace MSG.BlazorApp.Tests.Services;

public class HangfireDashboardAuthFilterTests
{
    [Fact]
    public void AuthorizeHttpContext_WhenUnauthenticated_ReturnsFalse()
    {
        var httpContext = new DefaultHttpContext();

        var result = HangfireDashboardAuthFilter.AuthorizeHttpContext(httpContext);

        result.Should().BeFalse();
    }

    [Fact]
    public void AuthorizeHttpContext_WhenAuthenticatedButNotAdmin_ReturnsFalse()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.Name, "user@test.com") },
                authenticationType: "Test"))
        };

        var result = HangfireDashboardAuthFilter.AuthorizeHttpContext(httpContext);

        result.Should().BeFalse();
    }

    [Fact]
    public void AuthorizeHttpContext_WhenAuthenticatedAdmin_ReturnsTrue()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.Name, "admin@test.com"),
                    new Claim(ClaimTypes.Role, "Admin")
                },
                authenticationType: "Test"))
        };

        var result = HangfireDashboardAuthFilter.AuthorizeHttpContext(httpContext);

        result.Should().BeTrue();
    }
}
```

- [ ] **Step 2: Run tests — expect compile error**

Run:
```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~HangfireDashboardAuthFilterTests"
```
Expected: Compile error — `HangfireDashboardAuthFilter` does not exist.

- [ ] **Step 3: Implement HangfireDashboardAuthFilter**

Create `src/MSG.BlazorApp.Infrastructure/Services/HangfireDashboardAuthFilter.cs`:

```csharp
using Hangfire.Dashboard;
using Microsoft.AspNetCore.Http;

namespace MSG.BlazorApp.Infrastructure.Services;

public class HangfireDashboardAuthFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
        => AuthorizeHttpContext(context.GetHttpContext());

    internal static bool AuthorizeHttpContext(HttpContext httpContext)
        => httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("Admin");
}
```

- [ ] **Step 4: Run tests — expect all pass**

Run:
```
dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~HangfireDashboardAuthFilterTests"
```
Expected: `3 passed, 0 failed`.

- [ ] **Step 5: Commit**

Run:
```
git add src/MSG.BlazorApp.Infrastructure/Services/HangfireDashboardAuthFilter.cs tests/MSG.BlazorApp.Tests/Services/HangfireDashboardAuthFilterTests.cs
```
Then:
```
git commit -m "feat(jobs): add HangfireDashboardAuthFilter with unit tests"
```

---

### Task 4: Wire Up Hangfire (DI, Storage, Program.cs)

**Files:**
- Create: `src/MSG.BlazorApp.Infrastructure/Jobs/RecurringJobsSetup.cs`
- Modify: `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`
- Modify: `src/MSG.BlazorApp.Web/appsettings.json`
- Modify: `src/MSG.BlazorApp.Web/Program.cs`

**Interfaces:**
- Consumes: `HangfireBackgroundJobService` (Task 2), `HangfireDashboardAuthFilter` (Task 3)

- [ ] **Step 1: Create RecurringJobsSetup**

Create `src/MSG.BlazorApp.Infrastructure/Jobs/RecurringJobsSetup.cs`:

```csharp
using Hangfire;

namespace MSG.BlazorApp.Infrastructure.Jobs;

public static class RecurringJobsSetup
{
    public static void RegisterAll(IRecurringJobManager manager)
    {
        // No recurring jobs registered yet — add future jobs here, e.g.:
        // manager.AddOrUpdate<IReportService>(
        //     "daily-report",
        //     x => x.GenerateDailyReportAsync(CancellationToken.None),
        //     Cron.Daily(hour: 2),
        //     new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
    }
}
```

- [ ] **Step 2: Update InfrastructureServiceExtensions.cs**

Replace the entire content of `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` with:

```csharp
using Hangfire;
using Hangfire.PostgreSql;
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

        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.EnableRetryOnFailure();
            }), ServiceLifetime.Scoped);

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
        .AddDefaultTokenProviders()
        .AddClaimsPrincipalFactory<ApplicationUserClaimsPrincipalFactory>();

        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/login";
            options.LogoutPath = "/logout";
            options.AccessDeniedPath = "/access-denied";
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
        });

        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseFilter(new AutomaticRetryAttribute
            {
                Attempts = 5,
                DelaysInSeconds = new[] { 60, 300, 900, 1800, 3600 }
            })
            .UsePostgreSqlStorage(c =>
                c.UseNpgsqlConnection(connectionString),
                new PostgreSqlStorageOptions
                {
                    SchemaName = "hangfire",
                    PrepareSchemaIfNecessary = true
                }));

        services.AddHangfireServer(options =>
        {
            options.Queues = configuration.GetSection("Hangfire:Queues").Get<string[]>()
                ?? new[] { "critical", "default", "low" };
            options.WorkerCount = configuration.GetValue("Hangfire:WorkerCount", Environment.ProcessorCount * 2);
        });

        services.AddScoped<IBackgroundJobService, HangfireBackgroundJobService>();
        services.AddScoped<IImageService, ImageService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IEmailSender, EmailSenderStub>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ILogFileService, LogFileService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<SeedDataService>();

        return services;
    }
}
```

- [ ] **Step 3: Update appsettings.json**

In `src/MSG.BlazorApp.Web/appsettings.json`, add the `Hangfire` section between `"Features"` and `"AllowedHosts"`. Replace:

```json
  "Features": {
    "EnableRegistration": true
  },
  "AllowedHosts": "*"
}
```

With:

```json
  "Features": {
    "EnableRegistration": true
  },
  "Hangfire": {
    "WorkerCount": 4,
    "Queues": [ "critical", "default", "low" ]
  },
  "AllowedHosts": "*"
}
```

- [ ] **Step 4: Update Program.cs — add usings**

At the top of `src/MSG.BlazorApp.Web/Program.cs`, add after the existing using statements:

```csharp
using Hangfire;
using Hangfire.Dashboard;
using MSG.BlazorApp.Infrastructure.Jobs;
using MSG.BlazorApp.Infrastructure.Services;
```

- [ ] **Step 5: Update Program.cs — add dashboard middleware**

In `src/MSG.BlazorApp.Web/Program.cs`, after `app.UseAuthorization();`, add the dashboard middleware. Replace:

```csharp
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseAntiforgery();
```

With:

```csharp
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseHangfireDashboard("/jobs", new DashboardOptions
    {
        DashboardTitle = "MSG Admin — Background Jobs",
        Authorization = new[] { new HangfireDashboardAuthFilter() },
        IsReadOnlyFunc = context =>
            !context.GetHttpContext().User.IsInRole("Admin")
    });
    app.UseAntiforgery();
```

- [ ] **Step 6: Update Program.cs — bootstrap recurring jobs**

In `src/MSG.BlazorApp.Web/Program.cs`, after the seeder block, add the recurring jobs bootstrap. Replace:

```csharp
    using (var scope = app.Services.CreateScope())
    {
        var seeder = scope.ServiceProvider.GetRequiredService<SeedDataService>();
        await seeder.SeedAsync();
    }

    if (!app.Environment.IsDevelopment())
```

With:

```csharp
    using (var scope = app.Services.CreateScope())
    {
        var seeder = scope.ServiceProvider.GetRequiredService<SeedDataService>();
        await seeder.SeedAsync();
    }

    var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
    RecurringJobsSetup.RegisterAll(recurringJobs);

    if (!app.Environment.IsDevelopment())
```

- [ ] **Step 7: Build to verify**

Run:
```
dotnet build MSG.BlazorApp.slnx
```
Expected: `Build succeeded. 0 Error(s).`

- [ ] **Step 8: Run all tests**

Run:
```
dotnet test MSG.BlazorApp.slnx
```
Expected: All tests pass.

- [ ] **Step 9: Commit**

Run:
```
git add src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs src/MSG.BlazorApp.Infrastructure/Jobs/RecurringJobsSetup.cs src/MSG.BlazorApp.Web/Program.cs src/MSG.BlazorApp.Web/appsettings.json
```
Then:
```
git commit -m "feat(jobs): wire up Hangfire storage, DI, dashboard middleware, and recurring job bootstrap"
```

---

### Task 5: Localization Keys + Nav Link

**Files:**
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`
- Modify: `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`
- Modify: `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`

- [ ] **Step 1: Add Nav.Jobs to Spanish resx**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx`, after the `Nav.EntityLog` entry (line 53), add:

```xml
  <data name="Nav.Jobs" xml:space="preserve"><value>Trabajos</value></data>
```

The Navigation section should now end with:
```xml
  <data name="Nav.Audit" xml:space="preserve"><value>Auditoría</value></data>
  <data name="Nav.Logs" xml:space="preserve"><value>Registros</value></data>
  <data name="Nav.EntityLog" xml:space="preserve"><value>Historial de Cambios</value></data>
  <data name="Nav.Jobs" xml:space="preserve"><value>Trabajos</value></data>
```

- [ ] **Step 2: Add Nav.Jobs to English resx**

In `src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx`, after the `Nav.EntityLog` entry, add:

```xml
  <data name="Nav.Jobs" xml:space="preserve"><value>Jobs</value></data>
```

- [ ] **Step 3: Add Jobs nav link to NavMenu.razor**

In `src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`, replace:

```razor
    <AuthorizeView Roles="Admin">
        <MudNavGroup Title="@L["Nav.Audit"]" Icon="@Icons.Material.Filled.AdminPanelSettings" Expanded="false">
            <MudNavLink Href="/audit/logs" Icon="@Icons.Material.Filled.Article" Match="NavLinkMatch.Prefix">
                @L["Nav.Logs"]
            </MudNavLink>
            <MudNavLink Href="/audit/entity-log" Icon="@Icons.Material.Filled.ManageSearch" Match="NavLinkMatch.Prefix">
                @L["Nav.EntityLog"]
            </MudNavLink>
        </MudNavGroup>
    </AuthorizeView>
```

With:

```razor
    <AuthorizeView Roles="Admin">
        <MudNavGroup Title="@L["Nav.Audit"]" Icon="@Icons.Material.Filled.AdminPanelSettings" Expanded="false">
            <MudNavLink Href="/audit/logs" Icon="@Icons.Material.Filled.Article" Match="NavLinkMatch.Prefix">
                @L["Nav.Logs"]
            </MudNavLink>
            <MudNavLink Href="/audit/entity-log" Icon="@Icons.Material.Filled.ManageSearch" Match="NavLinkMatch.Prefix">
                @L["Nav.EntityLog"]
            </MudNavLink>
        </MudNavGroup>
        <MudNavLink Href="/jobs" Icon="@Icons.Material.Filled.WorkHistory" Match="NavLinkMatch.Prefix">
            @L["Nav.Jobs"]
        </MudNavLink>
    </AuthorizeView>
```

- [ ] **Step 4: Build to verify**

Run:
```
dotnet build MSG.BlazorApp.slnx
```
Expected: `Build succeeded. 0 Error(s).`

- [ ] **Step 5: Run all tests**

Run:
```
dotnet test MSG.BlazorApp.slnx
```
Expected: All tests pass.

- [ ] **Step 6: Commit**

Run:
```
git add src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor
```
Then:
```
git commit -m "feat(jobs): add Jobs nav link and Nav.Jobs localization keys"
```
