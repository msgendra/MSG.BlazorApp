---
name: project-background-jobs
description: Hangfire background job infrastructure — IBackgroundJobService, dashboard, storage, recurring jobs, known gotchas
metadata:
  type: project
---

Background job infrastructure is fully wired. Hangfire.AspNetCore (v1.8.23) + Hangfire.PostgreSql (v1.21.1). Jobs persist to the existing PostgreSQL DB under a dedicated `hangfire` schema (auto-created — no EF migration needed).

**Why:** Needed for email sending and other async tasks that shouldn't block the UI (fire-and-forget, delayed, recurring).

**How to apply:** When adding any background work, inject `IBackgroundJobService` and call the appropriate method. Never reference Hangfire types outside Infrastructure and Web.

## Key Files

| File | Purpose |
|---|---|
| `src/MSG.BlazorApp.Application/Interfaces/IBackgroundJobService.cs` | Interface callers depend on — zero Hangfire references |
| `src/MSG.BlazorApp.Infrastructure/Services/HangfireBackgroundJobService.cs` | Thin delegation to `IBackgroundJobClient` / `IRecurringJobManager` |
| `src/MSG.BlazorApp.Infrastructure/Services/HangfireDashboardAuthFilter.cs` | Gates `/jobs` dashboard to authenticated Admin role |
| `src/MSG.BlazorApp.Infrastructure/Jobs/RecurringJobsSetup.cs` | Central registry for all CRON jobs — add new recurring jobs here |
| `src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs` | Hangfire DI registration lives here (with all other services) |

## Using IBackgroundJobService

Inject `IBackgroundJobService` (scoped) into any service or component:

```csharp
// Fire-and-forget (runs immediately in background)
_jobs.Enqueue<IEmailSender>(x => x.SendEmailAsync(to, subject, body));

// Delayed (runs after a delay)
_jobs.Schedule<IEmailSender>(x => x.SendEmailAsync(to, subject, body), TimeSpan.FromHours(24));
_jobs.Schedule<IEmailSender>(x => x.SendEmailAsync(to, subject, body), DateTimeOffset.UtcNow.AddMinutes(30));

// Recurring (CRON — add to RecurringJobsSetup, not inline)
_jobs.AddOrUpdateRecurring<IMyService>("job-id", x => x.RunAsync(ct), Cron.Daily());
_jobs.RemoveRecurringIfExists("job-id");
```

## Adding a New Recurring Job

Add ONE line to `RecurringJobsSetup.RegisterAll`:

```csharp
manager.AddOrUpdate<IMyService>(
    "my-job-id",                              // unique, stable ID
    x => x.RunAsync(CancellationToken.None),
    Cron.Daily(hour: 2),
    new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });  // ALWAYS specify UTC
```

**Why always pass `TimeZoneInfo.Utc`:** The Hangfire default is server local time. A server timezone change would silently shift all recurring job schedules.

## Dashboard

- URL: `/jobs`
- Access: authenticated Admin role only
- `IsReadOnlyFunc` is present but effectively dead code — the `Authorization` filter already blocks all non-Admins before it fires. This is benign (Admins get full write access) but worth knowing if the access model ever changes.

## Storage Configuration

```json
// appsettings.json
"Hangfire": {
  "WorkerCount": 4,
  "Queues": [ "critical", "default", "low" ]
}
```

- Schema: `hangfire` (isolated from app tables, no EF migration)
- Global retry: 5 attempts with delays `60 → 300 → 900 → 1800 → 3600` seconds
- Per-job override: `[AutomaticRetry(Attempts = N)]` attribute on the job method

## Suppressing Hangfire Noise in Serilog

Hangfire logs every job poll and heartbeat at Information level — very noisy in the file sink. Suppress everything below Error:

```json
// appsettings.json — under Serilog:MinimumLevel:Override
"Hangfire": "Error",
"Hangfire.BackgroundJobServer": "Error",
"Hangfire.Server.BackgroundProcessingServer": "Error"
```

Error-level exceptions from job execution (e.g. a failed send) still appear. Job-level errors are also surfaced via `ILogger` injected into the job class itself — always inject and log before rethrowing so the error is visible in the file sink regardless.

## Gotchas

**Jobs that need DB access must use `IDbContextFactory<AppDbContext>`** — never a scoped `DbContext`. Background threads run outside the Blazor circuit scope; injecting a scoped `DbContext` directly will cause scope lifetime errors. See [[dotnet-architecture]] for the factory pattern.

**`InternalsVisibleTo` in Infrastructure.csproj** — added to expose `HangfireDashboardAuthFilter.AuthorizeHttpContext` (internal static) to the test project. This is intentional — do not remove it.

## Tests

- `tests/MSG.BlazorApp.Tests/Services/HangfireBackgroundJobServiceTests.cs` — 5 tests (Enqueue, Schedule×2, AddOrUpdateRecurring, RemoveRecurringIfExists)
- `tests/MSG.BlazorApp.Tests/Services/HangfireDashboardAuthFilterTests.cs` — 3 tests (unauthenticated→false, non-Admin→false, Admin→true)
- Tests use `Moq` and `FluentAssertions`. Auth filter tests use `DefaultHttpContext` directly (no Hangfire mocking needed).
