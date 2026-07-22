# Global Exception Handling & Logging Pattern — Design

**Date:** 2026-07-22
**Status:** Approved (pending write-up review)

## Problem

An audit of the current solution found that exception handling and logging are inconsistent and, in several places, absent:

- ~45 catch blocks across `Infrastructure/Services/*` swallow exceptions into `ServiceResult.Fail(ex.Message)` with **no `ILogger` call** — the stack trace is discarded and the raw (sometimes EF Core/Npgsql-originated) message is returned straight to the UI.
- A second group of services (`AuthService`, `UserService`, `RoleService`, `ProfileService`) have **no try/catch at all** — exceptions propagate uncaught into Blazor components.
- No `<ErrorBoundary>` and no `blazor-error-ui` banner exist anywhere in the component tree — an unhandled exception during render/event handling silently kills the SignalR circuit with zero user feedback.
- Hangfire jobs (`EmailSendJob`) inject an `ILogger` that is never called — job failures are visible only in the admin-only Hangfire dashboard, not in Serilog.
- Production Serilog `Default` level is `Error`, silently dropping any `LogWarning`/`LogInformation` call.
- `appsettings.json` configures the `WithMachineName` enricher, but `Serilog.Enrichers.Environment` (the package that provides it) is not referenced — it either no-ops or throws at startup.
- No correlation ID ties a request's log lines together.
- The API project has no `IExceptionHandler`, so unhandled controller exceptions return a bare, uncustomized 500. The Web project's `UseExceptionHandler("/Error")` points at a page that doesn't exist.

Goal: a systematic pattern that guarantees any exception — including ones not explicitly anticipated — is logged with full context and does not crash the app silently.

## Scope

Full safety net in one design, covering: service-layer logging, Blazor UI-level containment, Hangfire job failure logging, Serilog configuration fixes, and the API project's exception handling. Correlation ID is scoped to HTTP requests only (not per-circuit Blazor interactions — see Non-Goals).

## Design

### 1. Shared service-execution helper

A static helper in `MSG.BlazorApp.Infrastructure` (e.g. `ServiceExecution`) that every service method routes through instead of a hand-written try/catch:

```csharp
public static class ServiceExecution
{
    public static async Task<ServiceResult<T>> ExecuteAsync<T>(
        ILogger logger,
        string operationName,
        Func<Task<ServiceResult<T>>> action)
    {
        try
        {
            return await action();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception in {Operation}", operationName);
            return ServiceResult<T>.Fail("An unexpected error occurred. Please try again.");
        }
    }

    // Non-generic ServiceResult overload for void-returning operations.
}
```

- Every service (~25) is updated to inject `ILogger<T>` (most don't have one today) and wrap each public method body in `ServiceExecution.ExecuteAsync(_logger, nameof(MethodName), async () => { ... })`.
- Services with no try/catch today (`AuthService`, `UserService`, `RoleService`, `ProfileService`) get wrapped the same way — closing the gap where exceptions from `UserManager`/`RoleManager`/`SignInManager` currently propagate raw.
- **Behavior change (intentional):** the UI no longer receives raw exception messages (e.g. Npgsql constraint text) — it receives a safe generic message. The real exception and stack trace go to Serilog via `LogError`.
- `ProfileService.UpdateAvatarAsync`'s unguarded file I/O (`Directory.CreateDirectory`, `File.Delete`, `File.Create`) is brought inside the wrapped method body so it's covered too.

### 2. Blazor global fallback

- Wrap `@Body` in `AdminLayout.razor` with `<ErrorBoundary>`, and wrap `<Found>` in `Routes.razor` with a second `<ErrorBoundary>` (covers pre-login pages like Login/Register, which don't use `AdminLayout`).
- Each boundary's `ChildContent`/`ErrorContent` renders a localized "Something went wrong" card with a reload button (full-page reload — the circuit is treated as unrecoverable, per the approved UX choice). New resx keys under `Errors.*`.
- Blazor's built-in `IErrorBoundaryLogger` already logs boundary-caught exceptions to `ILogger` by default — no custom logging plumbing needed here, only the UI.
- Add the standard `blazor-error-ui` div to `App.razor` (currently missing) as the fallback for circuit-level disconnects (lost SignalR connection) that an `ErrorBoundary` can't catch, since that's a different failure mode (transport-level, not a component exception).

### 3. Hangfire failure logging

A single global `IElectStateFilter` (e.g. `LogFailedJobsFilter`), registered once via `GlobalJobFilters.Filters.Add(new LogFailedJobsFilter())` at startup. On transition to `FailedState`, it logs via Serilog (job ID, method name, exception) so every current and future job gets failure visibility without per-job code. This replaces reliance on the Hangfire dashboard as the only failure signal and makes `EmailSendJob`'s currently-unused `ILogger` unnecessary (the filter supersedes it).

### 4. Serilog configuration fixes

- Add `Serilog.Enrichers.Environment` package reference (fixes the already-configured but non-functional `WithMachineName`).
- Change production `Default` minimum level from `Error` to `Warning` in `appsettings.json`, so `LogWarning` calls are no longer silently dropped. (`LogError` calls from the new helper already surface regardless, since `Error` > `Warning`.)
- Add lightweight middleware that pushes `HttpContext.TraceIdentifier` into `LogContext` for the duration of each HTTP request, so Web page loads and API controller actions get a shared correlation ID across their log lines.

### 5. API project

- Add `GlobalExceptionHandler : IExceptionHandler` in `MSG.BlazorApp.Api`, registered via `AddExceptionHandler<GlobalExceptionHandler>()` + `AddProblemDetails()`, plus `app.UseExceptionHandler()`. Logs the exception and returns a structured `ProblemDetails` response instead of today's uncustomized bare 500.
- Add a minimal `Error.razor` page in the Web project so the existing (but currently dangling) `app.UseExceptionHandler("/Error")` target actually resolves to something meaningful instead of falling through to the `<NotFound>` template.

## Non-Goals

- **Per-circuit Blazor correlation IDs.** Correlating every log line within one long-lived Blazor circuit (which spans many independent renders/event callbacks with no natural request boundary) is materially harder than HTTP correlation and isn't required to meet the core goal of catching unconsidered exceptions. Can be revisited later if diagnosing circuit-scoped issues becomes a recurring need.
- **New logging sinks** (Seq, Application Insights, etc.) — out of scope; existing Console + File sinks are kept as-is.
- **CQRS/MediatR adoption** — discussed separately in this session; not part of this design, and this pattern doesn't depend on it.
- **bUnit / component testing infrastructure** — not introduced solely for this feature. ErrorBoundary/fallback UI behavior is verified manually in-browser per the project's UI-testing convention.

## Testing

- Unit tests for `ServiceExecution.ExecuteAsync`: confirms `OperationCanceledException` rethrows unchanged, confirms a generic `Exception` is logged (verify via mocked `ILogger`) and converted to `ServiceResult.Fail` with the safe message (not the original exception text).
- Unit tests for `LogFailedJobsFilter`: confirms a job transitioning to `FailedState` triggers exactly one log call capturing the job ID and exception, using a mocked `ILogger`/Hangfire `ElectStateContext`.
- Existing service unit tests should continue to pass unchanged in their happy-path assertions; failure-path assertions that currently check `result.Message == ex.Message` will need updating to expect the new generic message instead.
- Blazor ErrorBoundary/fallback UI: manual verification in-browser (trigger a forced exception in a test page, confirm the reload card renders; confirm `blazor-error-ui` appears on simulated disconnect).
