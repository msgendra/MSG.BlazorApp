# Audit Log Feature

Entity-change history at `/audit/entity-log` (Admin only). Committed in `b2113df` (23 files, 1533 insertions). Captures Insert/Update/Delete on all EF-tracked entities via `SaveChangesAsync` override.

## Key Files

| File | Purpose |
|---|---|
| `src/MSG.BlazorApp.Domain/Attributes/AuditIgnoreAttribute.cs` | `[AuditIgnore]` — skip a property from audit capture |
| `src/MSG.BlazorApp.Domain/Entities/AuditLog.cs` | `AuditLog` entity + `AuditAction` enum (Insert/Update/Delete/SoftDelete) |
| `src/MSG.BlazorApp.Contracts/Audit/AuditLogDto.cs` | DTO with `GetParsedOldValues()` / `GetParsedNewValues()` → `Dictionary<string, JsonElement>?` |
| `src/MSG.BlazorApp.Application/Interfaces/IAuditLogService.cs` | `GetAuditLogsAsync(...)` + `GetAuditedTableNamesAsync()` |
| `src/MSG.BlazorApp.Infrastructure/Services/AuditLogService.cs` | Implements service using `IDbContextFactory<AppDbContext>` |
| `src/MSG.BlazorApp.Infrastructure/Persistence/AppDbContext.cs` | `SaveChangesAsync` override — captures before/after JSONB |
| `src/MSG.BlazorApp.Infrastructure/Migrations/20260627011927_AddAuditLogs.cs` | DB migration creating `AuditLogs` table |
| `src/MSG.BlazorApp.Web/Components/Pages/Admin/Audit/AuditLogList.razor[.cs]` | Server-side paginated table with table/action/user/date filters |
| `src/MSG.BlazorApp.Web/Components/Pages/Admin/Audit/AuditLogDetailDialog.razor[.cs]` | Property-level diff dialog — Update shows only changed properties |
| `tests/MSG.BlazorApp.Tests/Services/AuditLogServiceTests.cs` | 12 tests covering filters, pagination, sort, changed-count |

## EF ChangeTracker Capture

`AppDbContext.SaveChangesAsync` override (called before `base.SaveChangesAsync`):
- Opt-out via `AuditingEnabled = false` property on the entity class
- Skips properties with `[AuditIgnore]`
- Skips hardcoded sensitive properties: `PasswordHash`, `SecurityStamp`, `ConcurrencyStamp`
- For **Update**: records only properties that actually changed (old + new values)
- For **Insert**: records only new values; for **Delete**: records only old values
- `AuditLog.UserId` comes from `ICurrentUserService`

## Resx Keys

All under `AuditLog.*` namespace (in both `SharedResource.resx` and `SharedResource.en-US.resx`):
`AuditLog.Title`, `AuditLog.FilterTable`, `AuditLog.FilterAction`, `AuditLog.FilterUser`, `AuditLog.FilterDateRange`, `AuditLog.ColumnTimestamp`, `AuditLog.ColumnTable`, `AuditLog.ColumnAction`, `AuditLog.ColumnUser`, `AuditLog.ColumnEntityId`, `AuditLog.ColumnChanges`, `AuditLog.ColumnActions`, `AuditLog.NoEntries`, `AuditLog.SystemUser`, `AuditLog.DetailTitle`, `AuditLog.LoadError`

## Important Patterns & Gotchas

- Uses `IDbContextFactory<AppDbContext>` (ServiceLifetime.Scoped) — see `dotnet-architecture.md` for the full rationale
- `MudDateRangePicker` fires `DateRangeChanged(null)` on clear — guard: `_dateRange = range ?? new DateRange(null, null)`
- Date range "to" boundary: `End.Value.Date.AddDays(1).AddTicks(-1)` includes all events on the end date
- `MudTable.ServerData` cancel handling — see `dotnet-architecture.md` for the `OperationCanceledException` pattern
- `AuditLogService` registered as `services.AddScoped<IAuditLogService, AuditLogService>()` in `InfrastructureServiceExtensions.cs`
- `AuditAction.SoftDelete` is emitted when a soft-deletable entity is removed (EF intercept converts the `Deleted` state). The DTO mapping in `AuditLogService` (~line 96) maps it to display `"Delete"` so the UI shows a clean action name: `Action = a.Action == AuditAction.SoftDelete ? nameof(AuditAction.Delete) : a.Action.ToString()`
