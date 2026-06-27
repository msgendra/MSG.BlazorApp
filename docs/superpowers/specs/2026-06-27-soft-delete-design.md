# Soft Delete Feature Design

**Date:** 2026-06-27
**Status:** Approved

## Overview

Add opt-in soft delete support to the MSG.BlazorApp Clean Architecture stack. Entities opt in by extending a new `SoftDeletableEntity` base class. EF Core intercepts `Remove()` calls automatically, converting them to flagged updates. A global query filter hides deleted rows by default. A dedicated `AuditAction.SoftDelete` distinguishes soft deletes in the audit trail.

A new `ItemCategory` entity is introduced to validate the full stack end-to-end.

---

## Domain Layer

### `ISoftDeletableEntity` — `Domain/Interfaces/ISoftDeletableEntity.cs`

```csharp
public interface ISoftDeletableEntity
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAt { get; set; }
    string? DeletedBy { get; set; }
}
```

### `SoftDeletableEntity` — `Domain/Common/SoftDeletableEntity.cs`

Abstract base class. Entities opt in by extending this instead of `AuditableEntity`.

```csharp
public abstract class SoftDeletableEntity : AuditableEntity, ISoftDeletableEntity
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}
```

### `AuditAction` enum — `Domain/Entities/AuditLog.cs`

Add `SoftDelete` variant:

```csharp
public enum AuditAction { Insert, Update, Delete, SoftDelete }
```

---

## Infrastructure Layer

### `AppDbContext` — `OnModelCreating`

After all explicit `ToTable()` calls, apply a global `HasQueryFilter` to every entity type implementing `ISoftDeletableEntity`. Convention-based — no per-entity configuration required for new entities.

```csharp
foreach (var entityType in builder.Model.GetEntityTypes())
{
    if (typeof(ISoftDeletableEntity).IsAssignableFrom(entityType.ClrType))
    {
        var param = Expression.Parameter(entityType.ClrType, "e");
        var filter = Expression.Lambda(
            Expression.Not(Expression.Property(param, nameof(ISoftDeletableEntity.IsDeleted))),
            param);
        builder.Entity(entityType.ClrType).HasQueryFilter(filter);
    }
}
```

### `AppDbContext` — `SaveChangesAsync`

**Step 1 — Intercept soft deletes** (runs before audit field population):

Detect `EntityState.Deleted` entries on `ISoftDeletableEntity`, cancel the hard delete, and mark them as a flagged update instead.

```csharp
foreach (var entry in ChangeTracker.Entries<ISoftDeletableEntity>()
    .Where(e => e.State == EntityState.Deleted).ToList())
{
    entry.State = EntityState.Modified;
    entry.Entity.IsDeleted = true;
    entry.Entity.DeletedAt = now.UtcDateTime;
    entry.Entity.DeletedBy = userId;
}
```

**Step 2 — Skipped properties**

Add soft-delete fields to `_skippedProperties` so they are excluded from regular `Update` audit entries:

```csharp
private static readonly HashSet<string> _skippedProperties =
[
    "PasswordHash", "SecurityStamp", "ConcurrencyStamp",
    "NormalizedEmail", "NormalizedUserName",
    "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy",
    "IsDeleted", "DeletedAt", "DeletedBy"
];
```

**Step 3 — `BuildAuditLog` soft delete detection**

In `BuildAuditLog`, before resolving the `AuditAction`, check for a soft delete: entity state is `Modified`, entity implements `ISoftDeletableEntity`, and `IsDeleted` just changed to `true`. When detected, override the action to `AuditAction.SoftDelete`. Capture `OldValues` as the pre-soft-delete snapshot (all non-skipped properties at their original values); set `NewValues` to `null` — consistent with how hard deletes are recorded today.

---

## Test Entity — `ItemCategory`

### `Domain/Entities/ItemCategory.cs`

```csharp
public class ItemCategory : SoftDeletableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
}
```

### `AppDbContext` additions

```csharp
public DbSet<ItemCategory> ItemCategories => Set<ItemCategory>();
```

In `OnModelCreating`:
```csharp
builder.Entity<ItemCategory>().ToTable("ItemCategories");
```

The convention loop applies `HasQueryFilter` automatically — no explicit call needed.

### Migration

A new EF Core migration creates the `ItemCategories` table with columns:

| Column | Type | Nullable |
|---|---|---|
| Id | int (PK, identity) | No |
| Name | text | No |
| Description | text | Yes |
| ImageUrl | text | Yes |
| CreatedAt | timestamp | No |
| CreatedBy | text | Yes |
| UpdatedAt | timestamp | No |
| UpdatedBy | text | Yes |
| IsDeleted | bool | No (default false) |
| DeletedAt | timestamp | Yes |
| DeletedBy | text | Yes |

---

## Testing

Three unit test scenarios using `TestDbContextFactory` (SQLite in-memory):

| # | Scenario | Assertion |
|---|---|---|
| 1 | Soft delete intercept | After `Remove()` + `SaveChangesAsync`, row exists with `IsDeleted = true`, `DeletedAt` set, `DeletedBy` set |
| 2 | Query filter | After soft delete, normal query returns 0 results; `IgnoreQueryFilters()` returns the deleted row |
| 3 | Audit log | After soft delete, one `AuditLog` entry with `Action == AuditAction.SoftDelete` exists; regular `Update` entries do not include soft-delete fields |

---

## Constraints & Decisions

- **Hard delete is still possible** via `IgnoreQueryFilters()` + `Remove()` if ever needed; the intercept only fires on `ISoftDeletableEntity` instances.
- **`ApplicationUser` is NOT soft-deletable** — Identity manages user lifecycle separately via `IsActive`.
- **`AuditLog` is NOT soft-deletable** — it is already in `_skippedEntityTypes` and must never be deleted.
- **Restore (undelete)** is out of scope. To restore, set `IsDeleted = false` and clear the fields manually. No dedicated service method is provided.
- Soft-delete fields are excluded from regular `Update` audit entries via `_skippedProperties` to avoid noise.
