---
name: feature-module-removal-guide
description: Step-by-step guide to strip an optional feature module out of a project cloned from this template — worked example using the LinkedIn feature
metadata:
  type: project
---

This project is meant to double as a template: optional features live under a `Features/<Name>/` folder per layer, gated by exactly one config flag and one composition entry point per shared file, so a derived project can delete a feature it doesn't need as a self-contained unit. This doc is the checklist for actually doing that — using the **LinkedIn integration** ([[project-linkedin-integration]]) as the worked example, since it's the first feature built to this convention.

**Why:** Without a documented checklist, "just delete the folder" quietly misses the handful of shared-file touch-points every isolated feature necessarily has (DI registration, DbContext wiring, nav menu, permission keys, localization, migrations) — leaving dead references that don't compile, or worse, config/permission entries that silently do nothing.

**How to apply:** Before deleting anything, decide whether you want **full removal** (delete the code) or **just disable it** (see the flag-only path at the bottom — much cheaper, no code changes).

## Two Removal Levels

| Level | What it does | When to use |
|---|---|---|
| **Disable via flag** | Set the feature's `Features:<Name>Enabled` flag to `false` in `appsettings.json`. DI, endpoints, nav item, and recurring job all go dormant automatically. | You might want the feature later, or you're not sure yet. Zero code changes, fully reversible. |
| **Full removal** | Delete every file and edit listed below. | You're certain this project will never use the feature — keeps the codebase smaller and avoids maintaining unused code paths. |

**Known caveat with flag-only disabling:** as of the LinkedIn feature, disabling the flag does *not* fully gate the feature's own Blazor `@page` routes — Blazor registers `@page` components at compile time regardless of runtime config. LinkedIn's pages specifically handle this via an `IServiceProvider.GetService<T>()` lookup (falls back to a "feature disabled" panel instead of throwing) rather than a direct `[Inject]` of the gated service — if you add a new optional feature with its own admin pages, replicate that pattern (see `Connections.razor.cs`/`Composer.razor.cs`) rather than directly `[Inject]`-ing a service that might not be registered.

## Full Removal Checklist (LinkedIn Worked Example)

### 1. Delete the feature folders (one per layer)

```
src/MSG.BlazorApp.Domain/Entities/LinkedIn/
src/MSG.BlazorApp.Contracts/LinkedIn/
src/MSG.BlazorApp.Application/Features/LinkedIn/
src/MSG.BlazorApp.Infrastructure/Features/LinkedIn/
src/MSG.BlazorApp.Web/Components/Pages/Features/LinkedIn/
src/MSG.BlazorApp.Web/Extensions/LinkedInEndpointExtensions.cs
tests/MSG.BlazorApp.Tests/Features/LinkedIn/
tests/MSG.BlazorApp.Tests/Persistence/LinkedInPersistenceTests.cs
```

### 2. Delete the files the isolation convention didn't fully capture

Not every file for a feature necessarily ends up physically inside its `Features/<Name>/` folder — some land in the shared per-technical-layer folders that predate the convention. For LinkedIn specifically:

```
src/MSG.BlazorApp.Infrastructure/Settings/LinkedInSettings.cs
src/MSG.BlazorApp.Application/Validators/CreateLinkedInPostRequestValidator.cs
tests/MSG.BlazorApp.Tests/Validators/CreateLinkedInPostRequestValidatorTests.cs
tests/MSG.BlazorApp.Tests/Permissions/AppFeaturesTests.cs
```

**When adding a new feature to this template, prefer putting settings classes and validators under the feature's own `Features/<Name>/` folder instead of the shared `Settings/`/`Validators/` folders — LinkedIn didn't, and it's the one thing that made this step necessary.**

### 3. Remove the one-line entries from each shared composition file

Every one of these is *exactly* one `using` + one conditional block, by design — search the file for the feature name if a line number has drifted:

**`src/MSG.BlazorApp.Infrastructure/Extensions/InfrastructureServiceExtensions.cs`** — remove:
```csharp
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;   // top of file
```
```csharp
if (configuration.GetValue<bool>("Features:LinkedInEnabled"))
{
    services.AddLinkedInFeature(configuration);
}
```

**`src/MSG.BlazorApp.Web/Extensions/WebEndpointExtensions.cs`** — remove, from `MapWebEndpoints`:
```csharp
if (app.Configuration.GetValue<bool>("Features:LinkedInEnabled"))
{
    app.MapLinkedInEndpoints();
}
```

**`src/MSG.BlazorApp.Infrastructure/Jobs/RecurringJobsSetup.cs`** — remove the LinkedIn block and its `using`:
```csharp
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;

if (configuration.GetValue<bool>("Features:LinkedInEnabled"))
{
    manager.AddOrUpdate<LinkedInTokenRefreshJob>(
        "linkedin-token-refresh",
        x => x.RefreshExpiringTokensAsync(CancellationToken.None),
        Cron.Daily(hour: 3),
        new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
}
```
If no other recurring job needs the `IConfiguration configuration` parameter added for this feature, you can also revert `RegisterAll`'s signature back to `(IRecurringJobManager manager)` and update its one call site in `Program.cs` (`RecurringJobsSetup.RegisterAll(recurringJobs, app.Configuration);` → `RecurringJobsSetup.RegisterAll(recurringJobs);`) — optional, since leaving an unused parameter is harmless if another feature might reuse it.

**`src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor.cs`** — remove:
```csharp
private bool LinkedInEnabled => Configuration.GetValue<bool>("Features:LinkedInEnabled");
```
(Leave the `IConfiguration Configuration` injection itself if any other nav item also reads a feature flag.)

**`src/MSG.BlazorApp.Web/Components/Layout/NavMenu.razor`** — remove the whole block:
```razor
@if (LinkedInEnabled)
{
    <AuthorizeView Policy="Permission:LinkedIn.View">
        <MudNavGroup Title="@L["Nav.Social"]" ...>
            ...
        </MudNavGroup>
    </AuthorizeView>
}
```

### 4. Remove the `AppDbContext` wiring

**`src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs`** — remove:
```csharp
using MSG.BlazorApp.Domain.Entities.LinkedIn;   // top of file
```
```csharp
public DbSet<LinkedInConnection> LinkedInConnections => Set<LinkedInConnection>();
public DbSet<LinkedInPost> LinkedInPosts => Set<LinkedInPost>();
```
The two `builder.Entity<LinkedInConnection>(...)` / `builder.Entity<LinkedInPost>(...)` configuration blocks inside `OnModelCreating`.

### 5. Remove the permission entry

**`src/MSG.BlazorApp.Contracts/Permissions/AppFeatures.cs`** — remove:
```csharp
public const string LinkedIn = "LinkedIn";
```
and the `["Social"] = [LinkedIn]` entry from the `Groups` dictionary (delete the whole `"Social"` group if LinkedIn was the only feature in it).

### 6. Remove the localization keys

Remove every `<data name="LinkedIn.*">`, `<data name="Nav.LinkedIn*">`, `<data name="Nav.Social">`, and `<data name="Validation.LinkedIn*">` entry from **both**:
```
src/MSG.BlazorApp.Contracts/Localization/SharedResource.resx        (default/neutral culture — es)
src/MSG.BlazorApp.Contracts/Localization/SharedResource.en-US.resx
```

### 7. Remove the config sections

**`src/MSG.BlazorApp.Web/appsettings.json`** — remove `Features.LinkedInEnabled` and the whole top-level `LinkedIn` section.

### 8. Handle the migration

This is the one step that depends on your project's actual history:

- **If the `AddLinkedInFeature` migration has never been applied to any real database you care about** (a fresh clone, or a dev DB you're happy to drop and recreate): delete both migration files (`*_AddLinkedInFeature.cs`, `*_AddLinkedInFeature.Designer.cs`) from `src/MSG.BlazorApp.Infrastructure/Migrations/`, then regenerate `AppDbContextModelSnapshot.cs` by running `dotnet ef migrations add <AnyNextMigration>` (or manually reverting the snapshot's `LinkedInConnections`/`LinkedInPosts` entity blocks) — the snapshot must match the actual entity set or EF will complain about drift on the next migration.
- **If it has already been applied to a real database** (staging, production, or any DB you don't want to drop): do **not** delete the existing migration file — instead generate a new migration that drops the two tables (`dotnet ef migrations add RemoveLinkedInFeature`), review that it only contains `DropTable` calls for `LinkedInConnections`/`LinkedInPosts`, and apply it.

### 9. Clean up secrets

Remove any `LinkedIn:ClientSecret`/`LinkedIn:ClientId` entries from User Secrets (`dotnet user-secrets remove ...`) or environment variables/secrets manager in any environment where they were set.

## Sanity Check After Removal

```powershell
dotnet build MSG.BlazorApp.slnx
dotnet test MSG.BlazorApp.slnx
```

Also grep the whole solution for the feature name (`grep -ril linkedin src tests` or similar) — a clean removal leaves zero remaining references outside this memory file and the historical spec/plan docs under `docs/superpowers/`.
