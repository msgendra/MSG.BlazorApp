# Background Jobs — Design Spec

**Date:** 2026-06-27  
**Status:** Approved  
**Scope:** Add Hangfire background job infrastructure to MSG.BlazorApp. Email sending and other concrete jobs are out of scope for this implementation — only the infrastructure and abstraction layer are in scope.

---

## 1. Decision: Hangfire + PostgreSQL

**Selected option:** Hangfire with `Hangfire.PostgreSql` community storage provider.

**Requirements driving this choice:**
- All three job types needed: fire-and-forget, delayed, recurring
- Essential built-in monitoring dashboard
- Dashboard integrated into the existing admin app, protected by Admin role

**Rejected alternatives:**
- **Quartz.NET** — no built-in dashboard; would require custom Blazor UI
- **.NET BackgroundService** — no persistence (jobs lost on restart), no retries, no dashboard

---

## 2. Architecture & Layer Placement

Follows the existing Clean Architecture dependency rule: `Domain ← Contracts ← Application ← Infrastructure ← Web`.

| Layer | Responsibility |
|---|---|
| `Application` | `IBackgroundJobService` interface — the only abstraction callers depend on |
| `Infrastructure` | `HangfireBackgroundJobService` implementation, storage config, dashboard auth filter, `RecurringJobsSetup` |
| `Web` | `AddHangfireServer`, dashboard route at `/jobs`, nav link alongside existing Audit entry |

Hangfire NuGet references are confined to `Infrastructure` and `Web`. No other layer references Hangfire directly.

---

## 3. NuGet Packages

| Package | Project | Purpose |
|---|---|---|
| `Hangfire.AspNetCore` | `Infrastructure` + `Web` | Core + ASP.NET Core integration (`AddHangfire`, `AddHangfireServer`, `UseHangfireDashboard`) |
| `Hangfire.PostgreSql` | `Infrastructure` | Community PostgreSQL storage provider |

---

## 4. Storage Configuration

Uses the existing PostgreSQL connection string. Hangfire tables are isolated in a dedicated `hangfire` schema — no EF migration needed; Hangfire auto-creates its schema on first run.

```csharp
// InfrastructureServiceExtensions.cs
services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseFilter(new AutomaticRetryAttribute
    {
        Attempts = 5,
        DelaysInSeconds = new[] { 60, 300, 900, 1800, 3600 }
    })
    .UsePostgreSqlStorage(options =>
        options.UseNpgsqlConnection(connectionString),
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
```

### appsettings.json addition

```json
"Hangfire": {
  "WorkerCount": 4,
  "Queues": [ "critical", "default", "low" ]
}
```

---

## 5. Job Abstraction

### `IBackgroundJobService` (Application layer)

```csharp
public interface IBackgroundJobService
{
    string Enqueue<T>(Expression<Func<T, Task>> methodCall);
    string Schedule<T>(Expression<Func<T, Task>> methodCall, TimeSpan delay);
    string Schedule<T>(Expression<Func<T, Task>> methodCall, DateTimeOffset enqueueAt);
    void AddOrUpdateRecurring<T>(string jobId, Expression<Func<T, Task>> methodCall, string cronExpression);
    void RemoveRecurringIfExists(string jobId);
}
```

### `HangfireBackgroundJobService` (Infrastructure layer)

Thin delegation to `IBackgroundJobClient` and `IRecurringJobManager` — no business logic.

### Usage pattern

```csharp
// Fire-and-forget
_backgroundJobService.Enqueue<IEmailSender>(
    x => x.SendEmailAsync(user.Email, "Welcome!", body));

// Delayed
_backgroundJobService.Schedule<IEmailSender>(
    x => x.SendEmailAsync(user.Email, "Reminder", body),
    TimeSpan.FromHours(24));
```

---

## 6. Dashboard Integration

### Auth filter (`HangfireDashboardAuthFilter`, Infrastructure layer)

```csharp
public class HangfireDashboardAuthFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("Admin");
    }
}
```

### Dashboard route (Program.cs, Web layer)

```csharp
app.UseHangfireDashboard("/jobs", new DashboardOptions
{
    DashboardTitle = "MSG Admin — Background Jobs",
    Authorization = new[] { new HangfireDashboardAuthFilter() },
    IsReadOnlyFunc = context =>
        !context.GetHttpContext().User.IsInRole("Admin")
});
```

### Nav link

Added to the nav component alongside the existing **Audit** entry, visible only to Admins:

```razor
<AuthorizeView Roles="Admin">
    <MudNavLink Href="/jobs" Icon="@Icons.Material.Filled.WorkHistory">
        @L["Nav.Jobs"]
    </MudNavLink>
</AuthorizeView>
```

New localization keys added to both `es` and `en-US` `.resx` files:
- `Nav.Jobs` → `"Trabajos"` / `"Jobs"`

---

## 7. Recurring Jobs

A `RecurringJobsSetup` static class in Infrastructure holds all CRON registrations. Called once from `Program.cs` after `app.Build()`.

```csharp
public static class RecurringJobsSetup
{
    public static void RegisterAll(IRecurringJobManager manager)
    {
        // No recurring jobs registered yet — placeholder for future use.
        // Example:
        // manager.AddOrUpdate<IReportService>(
        //     "daily-report",
        //     x => x.GenerateDailyReportAsync(CancellationToken.None),
        //     Cron.Daily(hour: 2),
        //     new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
    }
}
```

```csharp
// Program.cs
var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
RecurringJobsSetup.RegisterAll(recurringJobs);
```

---

## 8. Error Handling & Retry

### Global policy (5 retries with exponential-ish backoff)

Set via `UseFilter` in `AddHangfire` (see Section 4):
- Attempts: 5
- Delays: 1 min → 5 min → 15 min → 30 min → 1 hour

### Per-job override

```csharp
[AutomaticRetry(Attempts = 3)]
public Task SendEmailAsync(...) { ... }

[AutomaticRetry(Attempts = 0)] // no retry
public Task DeactivateExpiredAccountsAsync() { ... }
```

### Failed jobs

After all retries are exhausted, jobs move to the **Failed** queue, visible in the dashboard. Admins can manually requeue or delete failed jobs. Serilog captures exceptions through the existing logging pipeline.

### Scoped services in job bodies

Jobs that require DB access must inject `IDbContextFactory<AppDbContext>` — not a scoped `DbContext` — consistent with the project's existing Blazor concurrency pattern.

---

## 9. Testing

### In scope

| Subject | Approach |
|---|---|
| `HangfireBackgroundJobService` | Unit — mock `IBackgroundJobClient` and `IRecurringJobManager` (both are interfaces) |
| `HangfireDashboardAuthFilter` | Unit — mock `DashboardContext` with fake `HttpContext`; cover unauthenticated, authenticated non-Admin, authenticated Admin |
| Future job classes | Unit — mock dependencies (e.g., `IEmailSender`), tested independently of Hangfire |

### Out of scope

Integration testing of Hangfire storage (schema creation, job persistence) — this is the library's responsibility, not application code.

---

## 10. Out of Scope (This Implementation)

- Concrete email job implementation (SMTP integration)
- Any other specific recurring or scheduled jobs
- Hangfire Pro features (batches, continuations)
- Multi-server / clustering setup
